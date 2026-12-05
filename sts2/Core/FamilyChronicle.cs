namespace SpireLegacy;

public sealed class ChronicleState
{
    public int schema;
    public HashSet<string> unlocked = new(), read = new(), settledRuns = new();
    public Dictionary<string, ClassHistory> classes = new();
    public string motto = "";
    public sealed class ClassHistory { public int returns, maxFloor, wins; }
}

/// <summary>Family-local progression. No native Timeline epochs or existing content are gated.</summary>
public static class FamilyChronicle
{
    public static bool Reconcile(FamilyProfile profile)
    {
        var state=profile.chronicle ??= new();var changed=state.schema==0;if(changed)state.schema=1;
        changed|=state.unlocked.Add("founding");
        if(profile.generation>0)changed|=state.unlocked.Add("first_return");
        if(profile.manor.Values.Any(level=>level>0))changed|=state.unlocked.Add("restoration");
        foreach(var cls in new[]{"knight","mage","ranger"}) {
            if(!state.classes.TryGetValue(cls,out var history))continue;
            if(history.maxFloor>=6)changed|=state.unlocked.Add(cls+"_lesson");
            if(history.wins>0)changed|=state.unlocked.Add(cls+"_victory");
        }
        if(!ValidMottoText(state.motto)) {state.motto="";changed=true;}
        // Load only range-checks heraldry, so a locked color or emblem (an edited save) falls back to the first free one.
        if(!FamilyHeraldry.Unlocked(profile,FamilyHeraldry.Color(profile.banner))) {profile.banner=0;changed=true;}
        if(!FamilyHeraldry.Unlocked(profile,FamilyHeraldry.Emblem(profile.emblem))) {profile.emblem=0;changed=true;}
        return changed;
    }
    public static void Record(FamilyProfile profile,FamilyProfile.FamilyRun run,int floors,bool victory)
    {
        var state=profile.chronicle;
        if(!state.settledRuns.Add(run.id))return;
        if(!state.classes.TryGetValue(run.heir.classId,out var history))state.classes[run.heir.classId]=history=new();
        history.returns=(int)Math.Min(int.MaxValue,(long)history.returns+1);
        history.maxFloor=Math.Max(history.maxFloor,Math.Max(0,floors));
        if(victory)history.wins=(int)Math.Min(int.MaxValue,(long)history.wins+1);
        Reconcile(profile);
    }
    public static IEnumerable<string> Relics(FamilyProfile profile)=>Design.Rows("family_chronicle")
        .Where(r=>r.Text("rewardKind")=="relic"&&profile.chronicle.unlocked.Contains(r.Text("id"))).Select(r=>r.Text("rewardId"));
    public static bool RelicAvailable(FamilyProfile profile,string key)
    {
        if(!Design.Rows("family_chronicle").Any(r=>r.Text("rewardKind")=="relic"&&r.Text("rewardId")==key))return true;
        return profile.active is {} run?run.chronicleRelics.Contains(key):Relics(profile).Contains(key);
    }
    public static string Progress(FamilyProfile profile,Design.Row entry,Func<string,string>? translate=null)
    {
        string Text(string english) => translate?.Invoke(english) ?? english;
        var cls=entry.Text("classId");var history=profile.chronicle.classes.GetValueOrDefault(cls);
        return cls is not ("knight" or "mage" or "ranger")?Text(entry.Text("requirement")):entry.Text("id").EndsWith("_victory")
            ?string.Format(Text("Victories: {0} / 1"), history?.wins??0)
            :string.Format(Text("Best completed climb: {0} / 6 floors"), Math.Min(6,history?.maxFloor??0));
    }
    public static string Reward(Design.Row entry,Func<string,string>? translate=null)
    {
        string Text(string english) => translate?.Invoke(english) ?? english;
        var reward = entry.Text("rewardKind") switch
        {
            "relic" => string.Format(Text("Unlock: {0} in future Heir reward and shop pools (not a starting relic)."),
                Text(Design.Get("heir_relics",entry.Text("rewardId")).Text("title"))),
            _ => Text("Unlock: an original family story entry.")
        };
        foreach (var heraldry in FamilyHeraldry.UnlockedBy(entry.Text("id")))
            reward += " " + string.Format(Text(heraldry.Text("kind") == "color" ? "Also unlocks the {0} banner color." : "Also unlocks the {0} banner emblem."), Text(heraldry.Text("name")));
        return reward;
    }
    /// <summary>Before 2.0.6 these were earned preset mottos, saved as their English text; they still display translated.</summary>
    public static readonly string[] PresetMottos=["Unbroken Oath","Living Archive","Open Trail"];
    public const int MottoMaxLength=40;
    private const string MottoPunctuation=" .,'!?-&:;";
    /// <summary>Written mottos: letters, digits and plain punctuation only, so they cannot inject card markup or format braces.</summary>
    public static bool ValidMottoText(string motto)=>motto.Length<=MottoMaxLength&&motto==motto.Trim()&&!motto.Contains("  ")&&motto.All(c=>char.IsLetterOrDigit(c)||MottoPunctuation.Contains(c));
    public static bool SelectMotto(FamilyProfile profile,string motto)
    {
        if(!ValidMottoText(motto))return false;
        profile.chronicle.motto=motto;return true;
    }
}
