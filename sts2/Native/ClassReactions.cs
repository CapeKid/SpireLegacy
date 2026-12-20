using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;

namespace SpireLegacy;

/// <summary>Per-class lines on shared family cards (sheets/class_reactions.json).</summary>
internal static class ClassReactions
{
    public static string? ClassOf(CardModel card) => card.IsMutable && card.Owner != null ? PlayerBloodlines.Heir(card.Owner).classId : null;
    public static bool Is(CardModel card, string key, string classId) => card is LegacyCard legacy && legacy.Key == key && ClassOf(card) == classId;
    // Mage lines that neither lose an Arcane Charge nor Overload (2.0.23: Heirloom Blade, Challenge).
    public static bool ChargeNeutral(CardModel card) => card is LegacyCard { Key: "birthright" or "heirloom_blade" or "challenge" } && ClassOf(card) == "mage";

    public static async Task OnPlay(LegacyCard card, PlayerChoiceContext context, CardPlay play)
    {
        if (card.DesignCard.Reaction is null || ClassOf(card) is not {} cls) return;
        var player = card.Owner; var n = card.DesignCard.ReactionAmount(cls); var counter = player.Creature.GetPower<P_class>();
        switch (card.Key, cls)
        {
            // Riders skip Dexterity: the Manor already scales the card's printed Block.
            case ("heirloom_blade", "knight"):
                await CreatureCmd.GainBlock(player.Creature, n, ValueProp.Unpowered, null); break;
            case ("knight_clean_armor", "knight"):
                if (counter != null) await counter.GainDiscipline(n); break;
            case ("family_motto", "knight"):
                if (counter is { Charges: 0 }) await counter.GainDiscipline(n); break;
            case ("banner_volley", "knight"):
                await CardEffects.Apply(context, "vigor", player.Creature, n, player.Creature, card); break;
            case ("family_motto" or "knight_clean_armor", "mage"):
                if (counter != null) counter.Charges += n; break;
            case ("knight_clean_armor", "ranger"):
                await CardPileCmd.Draw(context, n, player); break;
            // Family Motto always counts; Banner Volley counts only when paid, like any Attack.
            // Its own paid play adds the final step in P_class.AfterCardPlayed.
            case ("family_motto", "ranger"):
                if (counter != null) await counter.AdvanceRhythm(context, card, play, n); break;
            case ("banner_volley", "ranger"):
                if (counter != null) await counter.AdvanceRhythm(context, card, play, n - 1, play.Resources.EnergySpent > 0); break;
        }
    }

    // Last Stand (2.0.23): Block for the charges or Rhythm it spends.
    public static decimal BlockBonus(LegacyCard card)
    {
        if (card.DesignCard.Reaction is null || ClassOf(card) is not {} cls || card.Owner.Creature.GetPower<P_class>() is not {} counter) return 0;
        var n = card.DesignCard.ReactionAmount(cls);
        return (card.Key, cls) switch
        {
            ("knight_last_stand", "mage") => counter.Charges * n,
            ("knight_last_stand", "ranger") => counter.RhythmProgress * n,
            _ => 0
        };
    }

    public static decimal DamageBonus(LegacyCard card)
    {
        if (card.DesignCard.Reaction is null || ClassOf(card) is not {} cls || card.Owner.Creature.GetPower<P_class>() is not {} counter) return 0;
        var n = card.DesignCard.ReactionAmount(cls);
        return (card.Key, cls) switch
        {
            ("heirloom_blade", "ranger") when counter.AttacksThisTurn >= 2 => n,
            ("banner_volley", "mage") => counter.Charges * n,
            // Birthright (2.0.22): each class's line is conditional damage on top of 12 base.
            ("birthright", "knight") => card.Discipline * n,
            ("birthright", "mage") => Math.Min(15, counter.Charges * n),
            // AttacksThisTurn does not yet count Birthright itself while it deals damage.
            ("birthright", "ranger") => Math.Min(9, counter.AttacksThisTurn * n),
            // Challenge (2.0.23) reads the charges or Rhythm it spends; its own play is not counted yet.
            ("challenge", "mage") => counter.Charges * n,
            ("challenge", "ranger") => counter.RhythmProgress * n,
            _ => 0
        };
    }
}
