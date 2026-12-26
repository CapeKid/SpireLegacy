using System.Text.Json;

namespace SpireLegacy;

/// <summary>Compatible family JSON; game run saves remain owned by the StS2 engine.</summary>
public sealed class FamilyProfile
{
    public int schema=1;
    private string? storagePath, storageRevision;
    [System.Text.Json.Serialization.JsonIgnore] public string? RecoveryNotice {get; internal set;}
    internal void Track(string path,string? revision){storagePath=path;storageRevision=revision;}
    internal bool Expected(string path,string? revision)=>storagePath==path?storageRevision==revision:revision==null;
    internal void CopyStorage(FamilyProfile other){storagePath=other.storagePath;storageRevision=other.storageRevision;}
    public string familyId = Guid.NewGuid().ToString();
    public string family = "Ashford";
    public int banner, emblem, generation, crowns, lastEarned;
    public Dictionary<string, int> manor = new();
    // Version 1: Library and Healing Garden levels shorten the wait between bonus turns (Library) or fights (Garden). Files without the field are version 0.
    internal const int CurrentManorRules = 1;
    public int manorRules = CurrentManorRules;
    // Set when a family's old levels were converted, until the player has seen the explanation.
    public bool manorNotice;
    public List<Heir> offers = new();
    public Heir? selected;
    public FamilyRun? active;
    public string settledId = "";
    public ChronicleState chronicle = new();
    public sealed class Heir
    {
        public string name = "", classId = "knight";
        public List<string> traits = new();
    }
    public sealed class FamilyRun
    {
        public string id = "";
        public string familyId = "", family = "", motto = "";
        public ulong ownerNetId;
        public int generation, banner, emblem;
        public bool coop;
        public Heir heir = new();
        public int floors;
        public Dictionary<string, int> bonuses = new();
        // 0: "draw" and "heal" apply every turn and every fight (climbs begun before the change). 1: they are Library and Garden levels.
        public int manorRules;
        public bool quick;
        public List<string> chronicleRelics = new();
    }
    public static readonly JsonSerializerOptions JsonOptions = new() { IncludeFields = true, WriteIndented = true };
    private static readonly string[] Names = ["Ada", "Rowan", "Mira", "Alden", "Kit", "Iris", "Bram", "Sage", "Wren", "Theo", "June", "Vale"];
    public int Level(string id) => manor.GetValueOrDefault(id);
    public int Bonus(string effect) => Design.Rows("manor").Where(r => r.Text("effect") == effect).Sum(r => Level(r.Text("id")) * r.Number("perLevel"));
    // The Library draws every 5th turn at level 1 and every 2nd at level 4; the Garden heals after fights on the same scale. 0 means never.
    public static int BonusInterval(int level) => level <= 0 ? 0 : Math.Max(2, 6 - level);
    public const int GardenHeal = 2;
    public static bool Compatible(Design.Row a, Design.Row b) => a.Text("id") != b.Text("id") && !a.List("excludes").Contains(b.Text("id")) && !b.List("excludes").Contains(a.Text("id"));
    public void GenerateOffers(int seed)
    {
        var random = new Random(seed);
        var classes = Design.Rows("classes").OrderBy(_ => random.Next()).ToArray();
        var traits = Design.Rows("traits").Where(r => r.Flag("enabled")).ToArray();
        offers.Clear();
        foreach (var cls in classes)
        {
            var first = traits[random.Next(traits.Length)];
            var remaining = traits.Where(t => Compatible(first, t)).ToArray();
            if (remaining.Length == 0) throw new InvalidDataException("No compatible trait pair");
            var second = remaining[random.Next(remaining.Length)];
            offers.Add(new Heir { name = Names[random.Next(Names.Length)], classId = cls.Text("id"), traits = [first.Text("id"), second.Text("id")] });
        }
    }
    internal Heir[] BlitzOffers()
    {
        static bool Eligible(string id) => id is not ("revealallchests" or "itemsgoflying" or "cointimer");

        var pool = Design.Rows("traits").Where(row => row.Flag("enabled") && Eligible(row.Text("id"))).ToArray();
        var random = new Random(StableHash(familyId) ^ generation);
        return offers.Select(heir =>
        {
            if (heir.traits.All(Eligible)) return heir;

            var traits = heir.traits.Where(Eligible).Select(id => Design.Get("traits", id)).ToList();
            while (traits.Count < heir.traits.Count)
            {
                var compatible = pool.Where(candidate => traits.All(trait => Compatible(trait, candidate))).ToArray();
                traits.Add(compatible[random.Next(compatible.Length)]);
            }
            return new Heir { name = heir.name, classId = heir.classId, traits = traits.Select(row => row.Text("id")).ToList() };
        }).ToArray();
    }

    public FamilyRun Begin(int seed)
    {
        if (active is not null && active.id != settledId) throw new InvalidOperationException("Resume or abandon the unfinished heir first.");
        if (offers.Count == 0) GenerateOffers(seed);
        active = FamilySnapshot.Freeze(this,selected ?? offers[new Random(seed).Next(offers.Count)]);
        FamilyChronicle.Reconcile(this);
        active.chronicleRelics=FamilyChronicle.Relics(this).ToList();
        foreach (var effect in new[] { "hp", "strength", "dexterity", "draw", "gold", "heal" }) active.bonuses[effect] = Bonus(effect);
        selected = null;
        return active;
    }
    public int Settle(string runId, int floors, int gold, bool victory,int? reachedFloor=null)
    {
        if (active is null || active.familyId != familyId || active.id != runId || settledId == runId || chronicle.settledRuns.Contains(runId)) return 0;
        var percent = new HeirInheritance(active.heir).TraitCrownPercent;
        long basis = (long)Math.Max(0, floors) * Design.Get("systems", "legacy").Number("amount") + Math.Max(0, gold) / Design.Get("systems", "gold_conversion").Number("amount") + (victory ? Design.Get("systems", "victory").Number("amount") : 0);
        var earned = (int)Math.Min(int.MaxValue, basis * percent * (100L + active.bonuses.GetValueOrDefault("gold")) / 10000);
        // A family's first payout covers a real upgrade. Crowns only leave the bank through the Manor,
        // so an empty bank and an empty Manor mean the family has never been paid.
        if (basis > 0 && crowns == 0 && manor.Values.All(level => level == 0)) earned = Math.Max(earned, Design.Get("systems", "first_payout").Number("amount"));
        crowns = (int)Math.Min(int.MaxValue, (long)crowns + earned);
        lastEarned = earned; generation=(int)Math.Min(int.MaxValue,(long)generation+1); settledId = runId;
        FamilyChronicle.Record(this,active,reachedFloor??floors,victory);active = null;
        GenerateOffers(unchecked(generation * 1009 + StableHash(runId)));
        return earned;
    }
    private static int StableHash(string text) { var result = 0; foreach (var c in text) result = unchecked(result * 31 + c); return result; }
    public int Cost(Design.Row row) => Price(row, Level(row.Text("id")));
    private static int Price(Design.Row row, int level)
    {
        if (row.Json.TryGetProperty("costs", out var costs)) return costs[Math.Min(level, costs.GetArrayLength() - 1)].GetInt32();
        return level == 0 ? row.Number("firstCost") : row.Number("baseCost") + level * row.Number("costStep");
    }
    private bool Purchase(string id)
    {
        var row = Design.Rows("manor").SingleOrDefault(r=>r.Text("id")==id);
        if(row is null)return false;
        var prerequisite = row.Text("requires"); var price = Cost(row);
        if (active is not null || Level(id) >= row.Number("maxLevel") || crowns < price || (prerequisite != "none" && Level(prerequisite) == 0)) return false;
        crowns -= price; manor[id] = Level(id) + 1; return true;
    }
    public FamilyProfile? PreviewPurchases(IEnumerable<string> ids)
    {
        var trial = Trial();
        foreach (var id in ids) if (!trial.Purchase(id)) return null;
        return trial;
    }
    public bool CommitPurchases(IReadOnlyList<string> ids, string path)
    {
        var trial = PreviewPurchases(ids);
        if (ids.Count == 0 || trial is null) return false;
        FamilyChronicle.Reconcile(trial);
        Persist(trial,path); return true;
    }
    private FamilyProfile Trial()
    {
        var trial=JsonSerializer.Deserialize<FamilyProfile>(JsonSerializer.Serialize(this,JsonOptions),JsonOptions)!;
        trial.CopyStorage(this);return trial;
    }
    // The durable revision changes only after the atomic file replacement. Even if
    // the response fails afterward, live state must agree with the committed bank.
    private void Persist(FamilyProfile trial,string path)
    {
        var previous=(trial.storagePath,trial.storageRevision);
        try {trial.Save(path);}
        finally {
            if(previous!=(trial.storagePath,trial.storageRevision)) {
                crowns=trial.crowns;lastEarned=trial.lastEarned;generation=trial.generation;
                family=trial.family;banner=trial.banner;emblem=trial.emblem;
                manor=trial.manor;manorRules=trial.manorRules;manorNotice=trial.manorNotice;offers=trial.offers;selected=trial.selected;
                // Menu-only transactions must not detach the active object shared
                // with the native character's room-progress hooks.
                active=active is {} current&&trial.active is {} next&&FamilySnapshot.Serialize(current)==FamilySnapshot.Serialize(next)?current:trial.active;
                settledId=trial.settledId;chronicle=trial.chronicle;CopyStorage(trial);
            }
        }
    }
    public int CommitSettlement(FamilyRun run,ulong owner,int floors,int gold,bool victory,string path,int? reachedFloor=null)
    {
        if(!FamilySnapshot.CanSettle(this,run,owner))return 0;
        var trial=Trial();var earned=trial.Settle(run.id,floors,gold,victory,reachedFloor);
        Persist(trial,path);return earned;
    }
    // Reset current heir: drop the run record and heir selection only. Crowns, upgrades,
    // offers, name, motto, heraldry and the Chronicle stay as they are. A null id expects no record.
    internal bool CommitResetHeir(string? expectedRunId, string path)
    {
        if (active?.id != expectedRunId) return false;
        var trial = Trial();
        trial.active = null;
        trial.selected = null;
        Persist(trial, path);
        return true;
    }
    public bool CommitRunStart(FamilyRun run,string path)
    {
        FamilyData.Run(run);
        if(run.coop||run.familyId!=familyId||run.id==settledId||chronicle.settledRuns.Contains(run.id))return false;
        if(active?.id==run.id)return false;
        var trial=Trial();
        if(trial.active is {} old)trial.Settle(old.id,0,0,false,old.floors);
        trial.active=FamilySnapshot.Read(FamilySnapshot.Serialize(run));
        trial.active.generation=trial.generation;trial.active.quick=false;
        trial.selected=null;Persist(trial,path);return true;
    }
    public bool CommitAdoption(FamilyRun run,ulong owner,string path)
    {
        FamilyData.Run(run);
        if(((run.coop||run.ownerNetId!=0)&&run.ownerNetId!=owner)||run.familyId!=familyId)return false;
        if(run.id==settledId||chronicle.settledRuns.Contains(run.id))throw new InvalidDataException("This family has already settled the saved climb.");
        if(active is {} old&&old.id!=run.id)throw new InvalidDataException("A different local family climb is unfinished.");
        var trial=Trial();trial.active=FamilySnapshot.Read(FamilySnapshot.Serialize(run));trial.selected=null;
        Persist(trial,path);return true;
    }
    public bool CommitChronicleRead(string id,string path)
    {
        if(!chronicle.unlocked.Contains(id))return false;
        if(chronicle.read.Contains(id))return true;
        var trial=Trial();trial.chronicle.read.Add(id);Persist(trial,path);return true;
    }
    public bool DismissManorNotice(string path)
    {
        if(!manorNotice)return false;
        var trial=Trial();trial.manorNotice=false;Persist(trial,path);return true;
    }
    public bool CommitFamilyName(string name,string path)
    {
        var trial=Trial();trial.family=name;Persist(trial,path);return true;
    }
    public bool CommitBanner(int color,int symbol,string path)
    {
        var trial=Trial();trial.banner=color;trial.emblem=symbol;Persist(trial,path);return true;
    }
    public bool CommitMotto(string motto,string path)
    {
        var trial=Trial();if(!FamilyChronicle.SelectMotto(trial,motto))return false;
        if(trial.chronicle.motto!=chronicle.motto)Persist(trial,path);return true;
    }
    public bool CommitHeirSelection(Heir? heir,string path)
    {
        if(active!=null)return false;
        if(heir!=null)FamilyData.Heir(heir);
        var trial=Trial();trial.selected=heir==null?null:JsonSerializer.Deserialize<Heir>(JsonSerializer.Serialize(heir,JsonOptions),JsonOptions);
        Persist(trial,path);return true;
    }
    public void Save(string path)=>FamilyStore.Save(this,path);
    // Before version 1 the Library had one level (275 crowns) and the Healing Garden two (20, then 140).
    // A finished building stays finished; one Garden level stays level 1 and gets back the 5 crowns it now costs less.
    public bool ConvertManor()
    {
        if (manorRules >= CurrentManorRules) return false;
        manorRules = CurrentManorRules;
        var (library, garden) = (Level("library"), Level("garden"));
        if (library == 0 && garden == 0) return true;
        long refund = 0;
        // Levels retired long ago keep their old refunds.
        for (var level = 1; level < library; level++) refund += 350;
        for (var level = 2; level < garden; level++) refund += 100 + level * 40;
        if (library > 0) manor["library"] = 4;
        if (garden == 1) refund += 5;
        if (garden > 1) manor["garden"] = 4;
        crowns = (int)Math.Min(int.MaxValue, crowns + refund);
        return manorNotice = true;
    }
    public bool RefundRetiredLevels()
    {
        var changed = false;
        foreach (var row in Design.Rows("manor"))
        {
            var id = row.Text("id"); var old = Level(id); var max = row.Number("maxLevel");
            if (old <= max) continue;
            if (old > 5) throw new InvalidDataException("Invalid legacy manor level: " + id);
            long refund = 0;
            for (var level = max; level < old; level++) refund += Price(row, level);
            manor[id] = max; crowns = (int)Math.Min(int.MaxValue, crowns + refund); changed = true;
        }
        return changed;
    }
    public static FamilyProfile Load(string path)=>FamilyStore.Load(path);
}
