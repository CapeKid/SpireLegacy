using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;

namespace SpireLegacy;

// Owned-game fixture. The local card owner submits through the real ENet action queue.
internal static class CoopClassCardOracle
{
    private static readonly HashSet<string> Cards = Design.Rows("coop_cards").Select(row => row.Text("cardId")).ToHashSet();
    private static readonly HashSet<string> Powers = ["squire_edge", "sworn_protector", "household_guard", "arcane_tether", "quarry_mark", "lead_the_hunt"];

    internal static object Rewards(RunState run, ulong? owner)
    {
        var player = owner.HasValue ? run.Players.Single(player => player.NetId == owner) : PlayerBloodlines.LocalPlayer!;
        var rolls = new HashSet<string>();
        foreach (var room in new[] { RoomType.Monster, RoomType.Elite, RoomType.Boss })
        {
            var options = CardCreationOptions.ForRoom(player, room);
            for (var i = 0; i < 50; i++)
            {
                var cards = CardFactory.CreateForReward(player, 3, options).Select(result => result.Card).ToArray();
                foreach (var card in cards)
                {
                    if (card is LegacyCard legacy && (Cards.Contains(legacy.Key) || legacy.Key == "ranger_loaned_arrow"))
                        rolls.Add(legacy.Key);
                    run.RemoveCard(card);
                }
            }
        }
        return new { multiplayer = run.Players.Count > 1, found = rolls.Order().ToArray() };
    }

    internal static object Portraits() => Cards.Append("ranger_loaned_arrow").Order().Select(key =>
    {
        var card = (LegacyCard)NativeCards.Get(key);
        var row = Design.Get("card_art", Design.Get("cards", key).Text("art"));
        using var image = card.CustomPortrait.GetImage();
        return new { key, path = row.Text("path"), width = image.GetWidth(), height = image.GetHeight() };
    }).ToArray();

    internal static async Task Prepare(RunState run, string key, ulong owner, bool upgraded)
    {
        if (!Cards.Contains(key)) throw new ArgumentException("Expected a co-op reward card.", nameof(key));
        var ownerPlayer = run.Players.Single(player => player.NetId == owner);
        var combat = ownerPlayer.Creature.CombatState!;
        foreach (var enemy in combat.GetOpponentsOf(ownerPlayer.Creature))
        {
            enemy.SetMaxHpInternal(10000);
            enemy.SetCurrentHpInternal(10000);
        }
        foreach (var creature in combat.Creatures)
            foreach (var power in creature.Powers.Where(p => p is VulnerablePower or PoisonPower or CoveredPower || p is LegacyPower legacy && Powers.Contains(legacy.Key)).ToArray())
                await PowerCmd.Remove(power);

        foreach (var player in run.Players.OrderBy(player => player.NetId))
        {
            foreach (var held in player.PlayerCombatState!.Hand.Cards.ToArray())
                await CardPileCmd.Add(held, PileType.Discard);
            if (player.Creature.GetPower<P_class>() is { } counter)
                counter.Charges = key == "mage_charge_gift" && player == ownerPlayer ? 2 : 0;
            await PlayerCmd.GainEnergy(8, player);
            for (var i = 0; i < 8; i++)
                await CardPileCmd.Add(combat.CreateCard(ModelDb.Card<DefendIronclad>(), player), PileType.Draw, skipVisuals: true);
            await CardPileCmd.Add(combat.CreateCard(ModelDb.Card<DefendIronclad>(), player), PileType.Hand);
            for (var i = 0; i < 3; i++)
                await CardPileCmd.Add(combat.CreateCard(ModelDb.Card<StrikeIronclad>(), player), PileType.Hand);
        }
        var card = combat.CreateCard(NativeCards.Get(key), ownerPlayer);
        if (upgraded) CardCmd.Upgrade(card);
        await CardPileCmd.Add(card, PileType.Hand);
    }

    internal static object Snapshot(RunState run)
    {
        var combat = run.Players[0].Creature.CombatState!;
        return new
        {
            next = RunManager.Instance.ChecksumTracker.NextId,
            players = run.Players.OrderBy(player => player.NetId).Select(player => new
            {
                player.NetId, block = player.Creature.Block, energy = player.PlayerCombatState!.Energy,
                charges = player.Creature.GetPower<P_class>()?.Charges ?? 0,
                powers = Effects(player.Creature),
                hand = CardsIn(player, PileType.Hand), discard = CardsIn(player, PileType.Discard), exhaust = CardsIn(player, PileType.Exhaust)
            }).ToArray(),
            enemies = combat.Enemies.Select(enemy => new { hp = enemy.CurrentHp, powers = Effects(enemy) }).ToArray()
        };
    }

    private static object Effects(MegaCrit.Sts2.Core.Entities.Creatures.Creature creature) => creature.Powers
        .Select(power => new { key = power is LegacyPower legacy ? legacy.Key : power.GetType().Name, power.Amount, applier = power.Applier?.Player?.NetId })
        .OrderBy(power => power.key).ThenBy(power => power.applier).ToArray();

    private static object CardsIn(Player player, PileType pile) => CardPile.GetCards(player, [pile])
        .Select(card => new { key = Key(card), upgraded = card.IsUpgraded, owner = card.Owner.NetId }).ToArray();

    private static string Key(CardModel card) => card is LegacyCard legacy ? legacy.Key : card.GetType().Name;

    internal static async Task<object> ChooseUpgrades(int count)
    {
        var tree = (SceneTree)Engine.GetMainLoop();
        var limit = Time.GetTicksMsec() + 15000;
        var hand = NCombatRoom.Instance!.Ui.Hand;
        while (!hand.IsInCardSelection)
        {
            if (Time.GetTicksMsec() > limit) throw new TimeoutException("The receiving peer did not get Margin Notes' choice.");
            await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
        }
        var owner = PlayerBloodlines.LocalPlayer!;
        var choices = hand.ActiveHolders.Where(holder => holder.CardNode?.Model is { IsUpgradable: true } card && card.Owner == owner).Take(count).ToArray();
        if (choices.Length != count) throw new InvalidOperationException("The receiving peer has too few legal cards to upgrade.");
        var press = AccessTools.Method(typeof(NPlayerHand), "OnHolderPressed");
        foreach (var holder in choices) press.Invoke(hand, [holder]);
        AccessTools.Method(typeof(NPlayerHand), "OnSelectModeConfirmButtonPressed").Invoke(hand, [null]);
        return new { owner = owner.NetId, selected = choices.Length };
    }

    internal static async Task<object> Play(string key)
    {
        var player = PlayerBloodlines.LocalPlayer!;
        var card = player.PlayerCombatState!.Hand.Cards.First(card => Key(card) == key);
        var combat = player.Creature.CombatState!;
        var target = card.TargetType switch
        {
            TargetType.AnyAlly => combat.GetTeammatesOf(player.Creature).Single(c => c != player.Creature && c.IsPlayer && c.IsAlive),
            TargetType.AnyEnemy => combat.GetOpponentsOf(player.Creature).First(c => c.IsAlive),
            _ => null
        };
        var tracker = RunManager.Instance.ChecksumTracker;
        var before = tracker.NextId;
        var failure = CardPlayDiagnostics.LastFailure;
        if (!card.TryManualPlay(target)) throw new InvalidOperationException($"Native play refused {key} targeting {card.TargetType}.");
        await PowerAuditOracle.CoopCheckpoint(before + 1);
        if (card.Pile?.Type is PileType.Hand or PileType.Play || NCard.FindOnTable(card) != null || failure != CardPlayDiagnostics.LastFailure)
            throw new InvalidOperationException($"Native play did not resolve cleanly for {key}.");
        return new { key, target = card.TargetType.ToString(), targetOwner = target?.Player?.NetId, next = tracker.NextId, checksum = tracker.IsEnabled };
    }
}
