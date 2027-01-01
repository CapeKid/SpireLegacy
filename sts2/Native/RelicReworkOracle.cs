using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Combat.History.Entries;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.ValueProps;

namespace SpireLegacy;

internal static class RelicReworkOracle
{
    internal static bool Handles(string key) => key is "heirloom_brooch" or "wayfarer_ribbon" or
        "triune_crest" or "family_seal" or "legacy_hourglass" or "guardian_knot" or "scholar_bookmark" or "trail_compass";

    internal static async Task<object> Verify(RunState run, string key, bool up)
    {
        var player = run.Players.Single();
        var owner = player.Creature;
        var combat = owner.CombatState!;
        var state = player.PlayerCombatState!;
        await Until(() => state.Phase == PlayerTurnPhase.Play && !RunManager.Instance.ActionExecutor.IsRunning);
        var enemy = combat.GetOpponentsOf(owner).First(e => e.IsAlive);
        var context = new BlockingPlayerChoiceContext();
        var cls = PlayerBloodlines.Heir(player).classId;
        var relic = player.Relics.OfType<FamilyDropRelic>().SingleOrDefault(item => item.Key == key)
            ?? (FamilyDropRelic)HeirDropRelics.Get(key).ToMutable();
        if (!player.Relics.Contains(relic)) await RelicCmd.Obtain(relic, player);
        owner.SetMaxHpInternal(10000);
        owner.SetCurrentHpInternal(10000);
        foreach (var target in combat.GetOpponentsOf(owner))
        {
            target.SetMaxHpInternal(10000);
            target.SetCurrentHpInternal(10000);
        }
        foreach (var card in state.Hand.Cards.ToArray()) await CardPileCmd.Add(card, PileType.Draw, skipVisuals: true);

        async Task<CardModel> Add(string id, PileType pile = PileType.Hand)
        {
            var card = combat.CreateCard(NativeCards.Get(id), player);
            if (up) CardCmd.Upgrade(card);
            await CardPileCmd.Add(card, pile, CardPilePosition.Top, skipVisuals: true);
            return card;
        }
        async Task<int> Play(string id) => await PlayCard(await Add(id));
        async Task<int> PlayCard(CardModel card, bool returns = false)
        {
            var id = card.Id.Entry;
            var finished = Plays(card);
            var previous = CardPlayDiagnostics.LastFailure;
            Require(card.TryManualPlay(card.TargetType == TargetType.AnyEnemy ? enemy : null),
                $"Native play of {id} was refused at {state.Phase} with {state.Energy} Energy.");
            await Until(() => Plays(card) > finished && card.Pile?.Type != PileType.Play && !RunManager.Instance.ActionExecutor.IsRunning);
            Require(previous == CardPlayDiagnostics.LastFailure, "Relic play raised an error.");
            Require(card.Pile?.Type == PileType.Hand == returns, $"{id} ended in {card.Pile?.Type}.");
            return Plays(card) - finished;
        }
        int Plays(CardModel card) => CombatManager.Instance.History.Entries.OfType<CardPlayFinishedEntry>().Count(e => e.CardPlay.Card == card);
        // Cards made for this combat have no deck version; fixture cards are never left in hand.
        CardModel[] Made() => state.Hand.Cards.Where(card => card.DeckVersion == null).ToArray();
        void RequireCrestCard()
        {
            var made = (LegacyCard)Made().Single();
            Require(Design.Rows("card_pools").Any(r => r.Text("cardId") == made.Key && r.Text("scope") == "unique" && r.Text("classId") != cls),
                $"Crest made {made.Key}, which is not another class's card.");
            Require(made.EnergyCost.CostsX || made.EnergyCost.GetWithModifiers(CostModifiers.All) == 0, $"Crest card {made.Key} was not free.");
        }
        async Task NextTurn()
        {
            var turn = state.TurnNumber;
            CombatManager.Instance.SetReadyToEndTurn(player, false);
            await Until(() => state.Phase == PlayerTurnPhase.Play && state.TurnNumber > turn);
        }
        async Task RoundTrip()
        {
            var restored = (FamilyDropRelic)RelicModel.FromSerializable(relic.ToSerializable());
            Require(restored.CombatClaimed == relic.CombatClaimed && restored.TypeMask == relic.TypeMask &&
                restored.HourglassPending == relic.HourglassPending && restored.BookmarkIndex == relic.BookmarkIndex, "Relic progress did not round-trip.");
            await RelicCmd.Replace(relic, restored);
            relic = restored;
        }

        switch (key)
        {
            case "triune_crest":
                await PlayerCmd.GainEnergy(20, player);
                if (cls == "knight")
                {
                    var counter = owner.GetPower<P_class>()!;
                    await Play("knight_strike");
                    await counter.GainDiscipline(2);
                    Require(!relic.CombatClaimed, "Partial Discipline triggered Crest.");
                    Require(Made().Length == 0, "Partial Discipline made a card.");
                    await counter.GainDiscipline(1);
                    Require(counter.Charges == 3, "Discipline did not fill.");
                    RequireCrestCard();
                    counter.Charges = 0;
                    await counter.GainDiscipline(3);
                    Require(Made().Length == 1, "Crest paid twice.");
                }
                else if (cls == "mage")
                {
                    await Play("mage_guard");
                    await Play("mage_strike");
                    Require(!relic.CombatClaimed, "A single charge triggered Crest.");
                    await NextTurn();
                    await PlayerCmd.GainEnergy(20, player);
                    await Play("mage_guard");
                    await Play("mage_guard");
                    await Play("mage_guard");
                    await Play("mage_strike");
                    RequireCrestCard();
                }
                else
                {
                    for (var i = 1; i <= 6; i++)
                    {
                        await Play("ranger_strike");
                        var vulnerable = enemy.GetPowerAmount<VulnerablePower>();
                        Require(vulnerable == i / 3, "Hunter Rhythm did not apply the expected Vulnerable.");
                        if (i < 3) Require(Made().Length == 0, "Crest paid before Hunter Rhythm.");
                        else RequireCrestCard();
                    }
                }
                break;
            case "family_seal":
                await Play(cls + "_strike");
                await NextTurn();
                await Play(cls + "_guard");
                await Play("knight_forge_memory");
                Require(relic.TypeMask == 7 && !relic.CombatClaimed, "Family Seal did not retain the first turn's Attack.");
                await RoundTrip();
                await PlayerCmd.GainEnergy(4, player);
                Require(await Play(cls + "_guard") == 2 && await Play(cls + "_guard") == 1, "Family Seal did not replay exactly once.");
                break;
            case "legacy_hourglass":
                await PlayerCmd.LoseEnergy(state.Energy - 1, player);
                await NextTurn();
                Require(!relic.CombatClaimed && state.Energy == 3, "Hourglass triggered with only 1 unspent Energy.");
                await NextTurn();
                Require(relic.CombatClaimed && state.Energy == 6 && state.Hand.Cards.Count == 7, "Hourglass did not give 3 Energy and draw 2.");
                await NextTurn();
                Require(state.Energy == 3 && state.Hand.Cards.Count == 5, "Hourglass paid twice.");
                break;
            case "guardian_knot":
                await CreatureCmd.Damage(context, owner, 4, ValueProp.Move, enemy);
                Require(!relic.CombatClaimed, "Unblocked hit triggered Guardian Knot.");
                await CreatureCmd.LoseBlock(context, enemy, enemy.Block, null);
                await CreatureCmd.GainBlock(owner, 30, ValueProp.Unpowered, null);
                var (ownBlock, enemyHp) = (owner.Block, enemy.CurrentHp);
                await CreatureCmd.Damage(context, owner, 4, ValueProp.Move, enemy);
                Require(ownBlock > owner.Block && enemyHp - enemy.CurrentHp == ownBlock - owner.Block,
                    $"Guardian Knot returned {enemyHp - enemy.CurrentHp} of {ownBlock - owner.Block} damage.");
                enemyHp = enemy.CurrentHp;
                await CreatureCmd.Damage(context, owner, 4, ValueProp.Move, enemy);
                Require(enemy.CurrentHp == enemyHp, "Guardian Knot paid twice.");
                break;
            case "heirloom_brooch":
            {
                await PlayerCmd.GainEnergy(20, player);
                var classCard = FamilyDropRelic.ClassCard(cls);
                Require(relic.DynamicDescription.GetFormattedText().Contains(Design.Get("cards", classCard).Localized("name")), "Brooch does not name the class card.");
                Require(await Play(cls + "_strike") == 1 && !relic.CombatClaimed, "Brooch repeated another card.");
                Require(await Play(classCard) == 2 && relic.CombatClaimed, "Brooch did not repeat the class card.");
                await RoundTrip();
                Require(await Play(classCard) == 1, "Brooch paid twice.");
                Require(PlayerBloodlines.Eligible(player, key), "Brooch was not offered with the class card in the deck.");
                foreach (var starter in player.Deck.Cards.OfType<LegacyCard>().Where(card => card.Key == classCard).ToArray())
                    await CardPileCmd.RemoveFromDeck(starter, showPreview: false);
                Require(!PlayerBloodlines.Eligible(player, key), "Brooch was offered without the class card.");
                break;
            }
            case "wayfarer_ribbon":
            {
                await PlayerCmd.GainEnergy(20, player);
                var first = await Add(cls + "_strike");
                var energy = state.Energy;
                await PlayCard(first, returns: true);
                Require(relic.CombatClaimed && state.Energy == energy - 1, "Ribbon changed the first card's cost.");
                await RoundTrip();
                await PlayCard(first);
                Require(first.Pile?.Type == PileType.Discard && state.Energy == energy - 2, "Ribbon returned a card twice.");
                // A Power never returns and still uses up the Ribbon.
                await relic.BeforeCombatStart();
                await Play("knight_forge_memory");
                Require(relic.CombatClaimed, "A Power did not use up the Ribbon.");
                await Play(cls + "_strike");
                break;
            }
            case "scholar_bookmark":
            {
                await PlayerCmd.GainEnergy(20, player);
                var copy = state.DrawPile.Cards.OfType<LegacyCard>().First(card => card.Key == cls + "_guard" && card.DeckVersion != null);
                var original = copy.DeckVersion;
                await CardPileCmd.Add(copy, PileType.Hand, skipVisuals: true);
                await PlayCard(copy);
                Require(relic.Bookmarked == original, "Bookmark missed the last card played.");
                await Play(cls + "_strike");
                Require(relic.Bookmarked == original, "Bookmark kept a card that is not in the deck.");
                await RoundTrip();
                Require(relic.Bookmarked == original && relic.BookmarkIndex >= 0, "Bookmark was lost when saved.");
                // The check script continues into another combat to see the card arrive.
                break;
            }
            case "trail_compass":
            {
                await PlayerCmd.GainEnergy(20, player);
                int Strength() => owner.GetPowerAmount<StrengthPower>();
                int Dexterity() => owner.GetPowerAmount<DexterityPower>();
                var (strength, dexterity) = (Strength(), Dexterity());
                await Play(cls + "_strike");
                Require(Strength() == strength + 2 && Dexterity() == dexterity, "An opening Attack did not give 2 Strength.");
                await Play(cls + "_guard");
                await Play(cls + "_strike");
                Require(Strength() == strength + 2 && Dexterity() == dexterity, "Trail Compass paid twice.");
                await NextTurn();
                Require(Strength() == strength, "Trail Compass Strength outlasted the turn.");
                await PlayerCmd.GainEnergy(20, player);
                await Play(cls + "_guard");
                Require(Strength() == strength && Dexterity() == dexterity + 2, "An opening Skill did not give 2 Dexterity.");
                await NextTurn();
                Require(Dexterity() == dexterity, "Trail Compass Dexterity outlasted the turn.");
                await PlayerCmd.GainEnergy(20, player);
                await Play("knight_forge_memory");
                await Play(cls + "_strike");
                Require(Strength() == strength && Dexterity() == dexterity, "A Power did not set the Trail Compass direction.");
                break;
            }
        }
        Require(relic.CombatClaimed || key is "scholar_bookmark" or "trail_compass", "Relic failed to claim its combat use.");
        await RoundTrip();
        return new { key, up, cls, bookmark = relic.Bookmarked?.Id.ToString(), relic.CombatClaimed, relic.TypeMask, counter = relic.DisplayAmount, roundTrip = true, verified = true };
    }

    private static void Require(bool condition, string reason)
    {
        if (!condition) throw new InvalidDataException(reason);
    }

    private static async Task Until(Func<bool> done)
    {
        var tree = (SceneTree)Engine.GetMainLoop();
        var deadline = Time.GetTicksMsec() + 20000;
        while (!done())
        {
            if (Time.GetTicksMsec() > deadline) throw new TimeoutException("Relic rework fixture did not settle.");
            await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
        }
    }
}
