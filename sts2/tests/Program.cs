using SpireLegacy;
using System.Text.Json;

if(LifecycleChecks.Child(args)||PersistenceChecks.Child(args))return;
var count = 0;
void Check(bool value, string message) { count++; if (!value) throw new Exception(message); }
CoopChecks.Run(Check);
TraitChecks.Run(Check);
CrownChecks.Run(Check);
var coopFamilies=new[]{new FamilyProfile{family="First family",generation=3},new FamilyProfile{family="Second family",generation=7}};
var coopHeirs=new[]{new FamilyProfile.Heir{name="First",classId="knight",traits=["easybreakables"]},new FamilyProfile.Heir{name="Second",classId="mage",traits=[]}};
var coopRuns=coopFamilies.Select((p,i)=>FamilySnapshot.Freeze(p,coopHeirs[i],(ulong)(i+1),true)).ToArray();
for(var i=0;i<coopRuns.Length;i++) {
    var coopRun=coopRuns[i];var family=coopFamilies[i];family.active=coopRun;
    var restored=FamilySnapshot.ReadNetwork(FamilySnapshot.Serialize(coopRun),coopRun.ownerNetId);
    Check(restored.heir.classId==coopHeirs[i].classId&&restored.familyId==family.familyId&&!restored.quick,"Co-op heir identity and no quick-start");
    Check(FamilySnapshot.CanSettle(family,coopRun,coopRun.ownerNetId),"Owner may settle its active co-op climb");
    Check(!FamilySnapshot.CanSettle(family,coopRun,coopRun.ownerNetId+1),"Another player cannot settle the family");
    Check(!FamilySnapshot.CanSettle(coopFamilies[1-i],coopRun,coopRun.ownerNetId),"Other family cannot settle the coopRun");
    family.Settle(coopRun.id,3,0,false);
    Check(!FamilySnapshot.CanSettle(family,coopRun,coopRun.ownerNetId),"Settlement cannot repeat");
}
Check(coopRuns[0].familyId!=coopRuns[1].familyId&&coopRuns[0].id!=coopRuns[1].id,"Independent family and run IDs");
coopFamilies[0].selected=new(){classId="knight",traits=[]};var newerCoopRun=coopFamilies[0].Begin(3);coopFamilies[0].Settle(newerCoopRun.id,2,0,false);
var replayCrowns=coopFamilies[0].crowns;coopFamilies[0].active=coopRuns[0];
Check(!FamilySnapshot.CanSettle(coopFamilies[0],coopRuns[0],1),"Older settled snapshot cannot replay after another climb");
Check(coopFamilies[0].Settle(coopRuns[0].id,50,999,true)==0&&coopFamilies[0].crowns==replayCrowns,"Recorded run IDs prevent crown replay after an intervening settlement");
coopFamilies[0].active=null;
coopHeirs[0].traits.Clear();coopFamilies[0].family="Changed later";
Check(coopRuns[0].heir.traits.SequenceEqual(new[]{"easybreakables"})&&coopRuns[0].family=="First family","Ready snapshot is independent of later UI edits");
void RejectCoop(FamilyProfile.FamilyRun run,ulong sender,string reason) {
    var rejected=false;try{FamilySnapshot.ReadNetwork(FamilySnapshot.Serialize(run),sender);}catch{rejected=true;}
    Check(rejected,reason);
}
RejectCoop(coopRuns[0],99,"Authenticated sender must match snapshot owner");
var invalidCoop=FamilySnapshot.Read(FamilySnapshot.Serialize(coopRuns[0]));invalidCoop.bonuses["strength"]=999;
RejectCoop(invalidCoop,1,"Manor bonuses must stay within design limits");
invalidCoop=FamilySnapshot.Read(FamilySnapshot.Serialize(coopRuns[0]));invalidCoop.chronicleRelics.Add("invented_relic");
RejectCoop(invalidCoop,1,"Only original Chronicle unlocks synchronize");
invalidCoop=FamilySnapshot.Read(FamilySnapshot.Serialize(coopRuns[0]));invalidCoop.heir.traits.Add("easybreakables");
RejectCoop(invalidCoop,1,"Duplicate traits cannot synchronize");
Check(new HeirInheritance(coopRuns[0].heir).Has("first_attack_block_loss")&&!new HeirInheritance(coopRuns[1].heir).Has("first_attack_block_loss"),"Inherited mechanics are independent per owner");
var ancientScripts=new HashSet<string>();
Check(Design.Rows("ancient_dialogue").Count==48,"Eight Ancients, three classes, two visit conversations");
foreach(var npc in AncientConversation.Supported)foreach(var cls in new[]{"knight","mage","ranger"})foreach(var visits in new[]{0,1,4,10,100}) {
    var lines=AncientConversation.For(npc,cls,visits);
    Check(lines.Count==4&&lines.Select(l=>l.Ancient).SequenceEqual(new[]{true,false,true,false}),"Ancient/Heir speakers "+npc+cls);
    Check(lines.All(l=>l.Text.Length is >0 and <=160&&!l.Text.Contains('{')),"Readable literal dialogue "+npc+cls);
    if(visits<2)Check(ancientScripts.Add(string.Join("\n",lines.Select(l=>l.Text))),"Distinct first/return class dialogue "+npc+cls);
    else Check(lines.SequenceEqual(AncientConversation.For(npc,cls,1)),"Safe shared visit count "+npc+cls);
}
Check(AncientConversation.For("FUTURE_ANCIENT","unknown",100).All(l=>!string.IsNullOrWhiteSpace(l.Text)),"Original fallback for a future Ancient/class");
var ancients=Design.Rows("ancient_cards");
Check(ancients.Count==6&&ancients.Select(r=>r.Text("cardId")).Distinct().Count()==6,"Six distinct Ancient rewards");
foreach(var cls in new[]{"knight","mage","ranger"}) {
    var ancientPool=ancients.Where(r=>r.Text("classId")==cls).Select(r=>Design.Get("cards",r.Text("cardId"))).ToArray();
    Check(ancientPool.Length==2&&ancientPool.All(r=>r.Text("rarity")=="ANCIENT"&&r.Text("classId")==cls),cls+" dedicated Ancient rewards");
    foreach(var card in ancientPool) {
        Check(!Design.Pool(cls,true).Any(r=>r.Text("id")==card.Text("id")),"Ancient excluded from ordinary parity "+card.Text("id"));
        var normal=new CardDesign(card.Text("id"));var up=new CardDesign(card.Text("id"),true);
        Check(normal.Rules()!=up.Rules()||normal.Cost!=up.Cost||normal.Block!=up.Block||normal.Damage!=up.Damage,"Ancient useful upgrade "+card.Text("id"));
    }
}
var dropRelics=Design.Rows("heir_relics");
var stories=Design.Rows("family_chronicle");
Check(stories.Count==9&&stories.Select(r=>r.Text("id")).Distinct().Count()==9,"Nine original Chronicle entries");
Check(stories.All(r=>r.Text("story").Length is >200 and <1200&&!r.Text("story").Contains("Ironclad")),"Original readable story entries");
var freshStory=new FamilyProfile();FamilyChronicle.Reconcile(freshStory);
Check(freshStory.chronicle.unlocked.SetEquals(["founding"])&&!FamilyChronicle.Relics(freshStory).Any(),"Fresh family baseline story, three relics locked");
{
    var herald=new FamilyProfile();FamilyChronicle.Reconcile(herald);
    Check(FamilyHeraldry.Count("color")==7&&FamilyHeraldry.Count("emblem")==7,"Seven banner colors and seven emblems");
    var colors=new List<int>();var c=herald.banner;for(var i=0;i<8;i++){c=FamilyHeraldry.Next(herald,"color",c);colors.Add(c);}
    var emblems=new List<int>();var e=herald.emblem;for(var i=0;i<8;i++){e=FamilyHeraldry.Next(herald,"emblem",e);emblems.Add(e);}
    Check(colors.All(x=>x<4)&&emblems.All(x=>x<4)&&colors.Distinct().Count()==4,"Locked heraldry is skipped on a fresh family");
    herald.chronicle.classes["ranger"]=new(){maxFloor=6};herald.chronicle.classes["knight"]=new(){wins=1};FamilyChronicle.Reconcile(herald);
    Check(FamilyHeraldry.Next(herald,"emblem",3)==6&&FamilyHeraldry.Emblem(6).Text("id")=="emblem_compass","Ranger lesson unlocks the Compass emblem");
    Check(FamilyHeraldry.Next(herald,"color",3)==4&&FamilyHeraldry.Next(herald,"color",4)==0,"Knight victory unlocks Oath Crimson only");
    Check(FamilyChronicle.Reward(Design.Get("family_chronicle","mage_lesson")).Contains("Quill banner emblem")&&FamilyChronicle.Reward(Design.Get("family_chronicle","founding"))=="Unlock: an original family story entry.","Chronicle rewards name their heraldry");
    herald.banner=4;herald.emblem=6;var heraldRun=FamilySnapshot.Freeze(herald,new(){name="Flag",classId="knight",traits=[]},2,true);
    var heraldPeer=FamilySnapshot.ReadNetwork(FamilySnapshot.Serialize(heraldRun),2);
    Check(heraldPeer.banner==4&&heraldPeer.emblem==6&&FamilySnapshot.SameInheritance(heraldRun,heraldPeer),"Co-op snapshot freezes color and emblem");
    var pairedRun=System.Text.Json.Nodes.JsonNode.Parse(FamilySnapshot.Serialize(heraldRun))!;pairedRun.AsObject().Remove("emblem");pairedRun["banner"]=2;
    Check(FamilySnapshot.Read(pairedRun.ToJsonString()).emblem==2,"Saved run without emblem keeps its old paired emblem");
    Check(!FamilyChronicle.Reconcile(herald)&&herald.banner==4&&herald.emblem==6,"Unlocked heraldry survives reconciliation");
    var edited=new FamilyProfile{banner=5,emblem=4};
    Check(FamilyChronicle.Reconcile(edited)&&edited.banner==0&&edited.emblem==0,"Locked heraldry in a save falls back to the first free choice");
    var zhsDir=new DirectoryInfo(AppContext.BaseDirectory);while(zhsDir!=null&&!File.Exists(Path.Combine(zhsDir.FullName,"sts2","Localization","zhs.json")))zhsDir=zhsDir.Parent;
    var zhs=System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(zhsDir!.FullName,"sts2","Localization","zhs.json"))).RootElement;
    Check(FamilyChronicle.PresetMottos.All(m=>zhs.TryGetProperty(m,out _)),"Pre-2.0.6 preset mottos keep their zhs translation");
    var l10nDir=Path.Combine(zhsDir.FullName,"sts2","Localization");var l10nTokens=new System.Text.RegularExpressions.Regex(@"\{\{[^}]*\}\}|\{[^{}]*\}|!M!|\n");
    var heirLangs=System.Text.RegularExpressions.Regex.Match(File.ReadAllText(Path.Combine(zhsDir.FullName,"sts2","Native","HeirLocalization.cs")),@"Languages\s*=\s*\[([^\]]*)\]").Groups[1].Value.Split(',').Select(s=>s.Trim().Trim('"')).OrderBy(s=>s).ToArray();
    var l10nFiles=Directory.GetFiles(l10nDir,"*.json").Select(Path.GetFileNameWithoutExtension).OrderBy(s=>s).ToArray();
    Check(l10nFiles.Length==16&&l10nFiles.SequenceEqual(heirLangs),"Every shipped translation is registered in HeirLocalization.Languages");
    var zhsKeys=zhs.EnumerateObject().Select(p=>p.Name).OrderBy(s=>s,StringComparer.Ordinal).ToArray();
    foreach(var lang in l10nFiles) {
        var table=System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(l10nDir,lang+".json"))).RootElement;
        Check(table.EnumerateObject().Select(p=>p.Name).OrderBy(s=>s,StringComparer.Ordinal).SequenceEqual(zhsKeys),lang+" translates exactly the same English strings as zhs");
        foreach(var entry in table.EnumerateObject()) {
            var want=l10nTokens.Matches(entry.Name).Select(m=>m.Value).OrderBy(s=>s,StringComparer.Ordinal);var got=l10nTokens.Matches(entry.Value.GetString()!).Select(m=>m.Value).OrderBy(s=>s,StringComparer.Ordinal);
            Check(entry.Value.GetString()!.Trim().Length>0&&want.SequenceEqual(got),lang+" keeps placeholders in: "+entry.Name);
        }
    }
}
{var typed=new FamilyProfile();FamilyChronicle.Reconcile(typed);Check(FamilyChronicle.SelectMotto(typed,"Unbroken Oath")&&!stories.Any(r=>r.Text("rewardKind")=="motto"),"Mottos are typed freely, not Chronicle rewards");}
{
    var written=new FamilyProfile();FamilyChronicle.Reconcile(written);
    Check(FamilyChronicle.SelectMotto(written,"Never the same climb twice!")&&written.chronicle.motto=="Never the same climb twice!"&&!FamilyChronicle.Reconcile(written)&&written.chronicle.motto=="Never the same climb twice!","Written family motto is kept through reconciliation");
    Check(FamilyChronicle.SelectMotto(written,"家族永存"),"Written motto accepts non-Latin letters");
    foreach(var bad in new[]{"{Damage}","[gold]x[/gold]","Two\nlines"," padded","double  space",new string('a',FamilyChronicle.MottoMaxLength+1)})
        Check(!FamilyChronicle.SelectMotto(written,bad)&&written.chronicle.motto=="家族永存","Written motto rejects markup, braces, control text and overlong text: "+bad.Length);
    written.chronicle.motto="{Damage}";Check(FamilyChronicle.Reconcile(written)&&written.chronicle.motto=="","Reconciliation clears a malformed stored motto");
    Check(FamilyChronicle.SelectMotto(written,"")&&written.chronicle.motto=="","Motto can be cleared");
}
foreach(var storyClass in new[]{"knight","mage","ranger"}) {
    freshStory.selected=new(){classId=storyClass,traits=[]};var lessonRun=freshStory.Begin(81);
    Check(lessonRun.chronicleRelics.Count==FamilyChronicle.Relics(freshStory).Count(),"Run unlock snapshot");
    freshStory.Settle(lessonRun.id,5,0,false);
    Check(!freshStory.chronicle.unlocked.Contains(storyClass+"_lesson"),"Five floors below class lesson threshold");
    freshStory.selected=new(){classId=storyClass,traits=[]};lessonRun=freshStory.Begin(82);
    var priorCrowns=freshStory.crowns;freshStory.Settle(lessonRun.id,6,0,false);
    Check(freshStory.chronicle.unlocked.Contains(storyClass+"_lesson")&&!freshStory.chronicle.unlocked.Contains(storyClass+"_victory"),"Completed failed climb unlocks lesson without invented victory");
    var recorded=freshStory.chronicle.classes[storyClass].returns;
    Check(freshStory.Settle(lessonRun.id,50,999,true)==0&&freshStory.chronicle.classes[storyClass].returns==recorded,"Repeat settlement cannot add wins or rewards");
    Check(freshStory.chronicle.classes[storyClass].wins==0&&freshStory.crowns-priorCrowns==6*Design.Get("systems","legacy").Number("amount"),"Story adds no crown bonus");
    freshStory.selected=new(){classId=storyClass,traits=[]};var wonStoryRun=freshStory.Begin(83);
    freshStory.Settle(wonStoryRun.id,50,0,true);
    var victoryStory=Design.Get("family_chronicle",storyClass+"_victory");
    Check(freshStory.chronicle.unlocked.Contains(storyClass+"_victory")&&victoryStory.Text("rewardKind")=="story","Victory unlocks its original story");
}
Check(FamilyChronicle.SelectMotto(freshStory,"Open Trail"),"Family motto can be written");
Check(FamilyChronicle.Relics(freshStory).Distinct().Count()==3,"All class lessons unlock three shared family relics");
var frozenStory=new FamilyProfile();FamilyChronicle.Reconcile(frozenStory);frozenStory.selected=new(){classId="mage",traits=[]};var frozenStoryRun=frozenStory.Begin(1);
frozenStory.chronicle.classes["knight"]=new(){maxFloor=6};FamilyChronicle.Reconcile(frozenStory);
Check(!FamilyChronicle.RelicAvailable(frozenStory,"guardian_knot"),"New family unlock cannot alter active run eligibility");
frozenStory.Settle(frozenStoryRun.id,1,0,false);frozenStory.Begin(2);
Check(FamilyChronicle.RelicAvailable(frozenStory,"guardian_knot"),"Next run captures unlocked family relic");
Check(dropRelics.Count==11&&dropRelics.Select(r=>r.Text("id")).Distinct().Count()==11,"Ten exclusive drops and one shop relic");
Check(dropRelics.Single(r=>r.Text("rarity")=="Shop").Text("id")=="family_charter","Family Charter is the shop exclusive");
foreach(var relic in dropRelics)
{
    var maxExtra = relic.Text("id") == "legacy_hourglass" ? 3 : 1;
    Check((relic.Text("id")=="heirloom_brooch"?relic.Text("description").Replace("{Card}",""):relic.Text("description")).Contains('{')==false&&relic.Number("extra")<=maxExtra,"Complete bounded relic text/resources "+relic.Text("id"));
    Check(Design.Get("relic_art",relic.Text("id")).Text("license")=="MIT","Original relic artwork "+relic.Text("id"));
}
Check(Design.Rows("relic_art").Select(r=>r.Text("sha256")).Distinct().Count()==dropRelics.Count,"Distinct relic silhouettes");
var icons = Design.Rows("icon_art").Where(r => r.Text("kind") is "class" or "trait").ToList();
var emblemArt = Design.Rows("icon_art").Where(r => r.Text("kind") == "emblem").ToList();
Check(emblemArt.Count == FamilyHeraldry.Count("emblem") && FamilyHeraldry.Rows("emblem").All(e => emblemArt.Any(a => a.Text("id") == e.Text("id") && a.Text("license") == "MIT")), "Every banner emblem has original art");
var familyPotions=Design.Rows("heir_potions");
Check(familyPotions.Count==3&&familyPotions.Select(r=>r.Text("id")).Distinct().Count()==3,"Three exclusive potion identities");
foreach(var potion in familyPotions)
{
    Check(new[]{"Common","Uncommon","Rare"}.Contains(potion.Text("rarity"))&&new[]{"Self","AnyEnemy"}.Contains(potion.Text("target")),"Valid native potion rarity/target "+potion.Text("id"));
    Check(!potion.Text("description").Contains('{')&&potion.Number("amount")>0&&potion.Number("extra")>0,"Complete potion text/resources "+potion.Text("id"));
    Check(Design.Get("potion_art",potion.Text("id")).Text("license")=="MIT","Original potion artwork "+potion.Text("id"));
}
Check(Design.Rows("potion_art").Select(r=>r.Text("sha256")).Distinct().Count()==3,"Distinct potion silhouettes");
Check(icons.Count == Design.Rows("traits").Count + 3, "Every saved trait ID and class has an original icon");
Check(icons.Select(r => r.Text("sha256")).Distinct().Count() == icons.Count, "Original trait/class icons are distinct");
foreach (var trait in Design.Rows("traits")) Check(Design.Get("icon_art", "trait_" + trait.Text("id")).Text("license") == "MIT", "Original trait icon " + trait.Text("id"));
foreach (var cls in new[] { "knight", "mage", "ranger" }) Check(Design.Get("icon_art", "class_" + cls).Text("path").StartsWith("heir/icons/"), "Packaged original class icon " + cls);
var endingScripts = new HashSet<string>();
foreach (var cls in new[] { "knight", "mage", "ranger" })
foreach (var firstEnding in new[] { false, true })
{
    var lines = ArchitectConversation.ForClass(cls, firstEnding);
    Check(lines.Count == 4 && lines.Select(l => l.Architect).SequenceEqual(new[] { true, false, true, false }), cls + " ending alternates Architect and Heir");
    Check(lines.All(l => !string.IsNullOrWhiteSpace(l.Text) && !l.Text.Contains('{')), cls + " ending has complete literal dialogue");
    Check(endingScripts.Add(string.Join("\n", lines.Select(l => l.Text))), cls + " unique first/return ending");
}
Check(Design.Rows("cards").Count == 393, "Preserve every historical card");
var coopCards = Design.Rows("coop_cards");
Check(coopCards.Count == 15 && coopCards.Select(r => r.Text("cardId")).Distinct().Count() == 15, "Fifteen co-op cards");
foreach (var cls in new[] { "knight", "mage", "ranger" })
{
    var group = coopCards.Where(r => r.Text("classId") == cls).Select(r => Design.Get("cards", r.Text("cardId"))).ToArray();
    Check(group.Length == 5 && group.Count(c => c.Text("rarity") == "UNCOMMON") == 3 && group.Count(c => c.Text("rarity") == "RARE") == 2, cls + " co-op rarity split");
    Check(group.All(c => !Design.Pool(cls).Any(r => r.Text("id") == c.Text("id"))), cls + " co-op cards stay out of the solo pool");
    foreach (var card in group) Check(new CardDesign(card.Text("id")).Rules().Length > 0 && !new CardDesign(card.Text("id")).Rules().Contains("{n}"), "Co-op rules render " + card.Text("id"));
}
Check(Design.Get("cards", "ranger_loaned_arrow").Text("rarity") == "TOKEN" && !Design.Pool("ranger").Any(r => r.Text("id") == "ranger_loaned_arrow"), "Loaned Arrow is an unpooled token");
foreach (var cls in new[] { "knight", "mage", "ranger" })
{
    var pool = Design.Pool(cls).ToArray();
    Check(pool.Length == 86 && pool.Select(r => r.Text("id")).Distinct().Count() == 86, cls + " regular pool");
    Check(Design.Rows("card_pools").Count(r => r.Text("classId") == cls && r.Text("scope") == "shared") == 34, cls + " shared core");
    Check(Design.Rows("card_pools").Count(r => r.Text("classId") == cls && r.Text("scope") == "starter" && r.Text("cardId") == "family_motto") == 1, cls + " shared starter");
    Check(Design.Get("decks", cls).List("cards").Count(c => c == "family_motto") == 1 && Design.Get("decks", cls).List("cards").Count(c => c.EndsWith("_strike")) == 4, cls + " deck holds Family Motto and four Strikes");
    Check(new CardDesign("birthright").Rules(classId: cls).Split((char)10).Count(l => l.Contains(":")) == 1 && new CardDesign("birthright").Rules().Split((char)10).Count(l => l.Contains(":")) == 3, cls + " reaction line shows only the owner class");
    var expanded=Design.Pool(cls,true).ToArray();
    Check(expanded.Length==89 && expanded.Select(r=>r.Text("id")).Distinct().Count()==89,cls+" beta pool");
    foreach(var item in new[]{("COMMON",20,20),("UNCOMMON",36,38),("RARE",26,27)})
        Check(pool.Count(r=>r.Text("rarity")==item.Item1)==item.Item2 && expanded.Count(r=>r.Text("rarity")==item.Item1)==item.Item3,cls+" native "+item.Item1+" reward parity");
    Check(Design.Get("decks", cls).List("cards").Length == 10, cls + " starters");
}
foreach (var row in Design.Rows("cards"))
foreach (var upgrade in new[] { false, true })
{
    var card = new CardDesign(row.Text("id"), upgrade);
    Check(card.Cost >= 0 && card.Damage >= 0 && card.Block >= 0, card.Id + " valid stats");
    Check(!string.IsNullOrWhiteSpace(card.Rules()), card.Id + " full rules");
}
var traitIds = Design.Rows("traits").Where(r => r.Flag("enabled")).Select(r => r.Text("id")).ToArray();
foreach (var cls in new[] { "knight", "mage", "ranger" })
foreach (var starterId in Design.Get("decks", cls).List("cards").Distinct())
foreach (var upgraded in new[] { false, true })
{
    var ordinary = new CardDesign(starterId, upgraded);
    var pacifist = new CardDesign(starterId, upgraded, ["cantattack"]);
    if (ordinary.Row.Text("type") == "ATTACK")
    {
        Check(pacifist.Mercy && pacifist.Damage == 0 && pacifist.Block == 0 && pacifist.Cost == 1, starterId + " Mercy cannot supply free defense or damage");
        Check(pacifist.MercyPoison == (upgraded ? 3 : 2) && pacifist.Rules().Contains($"Apply {pacifist.MercyPoison} Poison") && !pacifist.Rules().Contains("Block"), starterId + " Mercy upgrade improves only Poison");
    }
    else Check(!pacifist.Mercy && pacifist.Block == ordinary.Block && pacifist.Rules() == ordinary.Rules(), starterId + " Pacifist preserves separate defensive starters");
}
Inheritance.CurrentHeir = () => new() { classId = "ranger", traits = ["cantattack"] };
Check(Inheritance.Has("pacifist") && Inheritance.Amount("pacifist") == 0, "Pacifist still forbids Attacks without granting opening Poison");
Inheritance.CurrentHeir = () => new();
Check(Design.Get("traits", "cantattack").Number("goldBonus") == 150, "Pacifist retains its requested crown bonus");
var pacifistPayout = new FamilyProfile { selected = new() { classId = "ranger", traits = ["cantattack"] } };
var pacifistRun = pacifistPayout.Begin(1);
Check(pacifistPayout.Settle(pacifistRun.id, 50, 200, true) == 382, "Pacifist grants its full +150% crown bonus, rounding once");
foreach (var upgraded in new[] { false, true })
{
    var ward = new CardDesign("mage_perfect_ward", upgraded);
    Check(ward.Cost == (upgraded ? 1 : 2) && ward.Magic == 1 && ward.Block == 5 && !ward.Retain && ward.Row.Flag("exhaust"),
        "Ward upgrades its cost to 1 and keeps one stack of Intangible");
    var timing = new CardDesign("ranger_perfect_timing", upgraded);
    Check(timing.Cost == (upgraded ? 2 : 3) && timing.Magic == 1 && timing.Amount("hpLoss") == 3, "Timing upgrade lowers setup cost without doubling recurring energy");
    Check(timing.Rules().Contains("gain 1 Energy") && timing.Rules().Contains("Lose 3 HP"), "Timing text matches its recurring energy and HP price");
    var tripwire = new CardDesign("ranger_tripwire", upgraded);
    Check(tripwire.Block == (upgraded ? 8 : 5) && tripwire.Amount("weak") == 1, "Tripwire upgrades defense without extending Weak");
}
foreach (var cardId in Design.Rows("card_pools").Select(r => r.Text("cardId")).Distinct())
{
    var normal = new CardDesign(cardId); var upgraded = new CardDesign(cardId, true);
    Check(normal.Cost != upgraded.Cost || normal.Damage != upgraded.Damage || normal.Block != upgraded.Block || normal.Retain != upgraded.Retain || normal.Innate != upgraded.Innate || normal.Exhaust != upgraded.Exhaust || normal.Ethereal != upgraded.Ethereal || normal.Rules() != upgraded.Rules(), cardId + " has an effective upgrade");
}
foreach (var upgraded in new[] { false, true })
{
    var angel = new CardDesign("knight_guardian_angel", upgraded);
    Check(angel.Cost == (upgraded ? 1 : 2) && angel.Magic == 1, "Guardian Angel upgrades efficiency instead of prevention capacity");
    var siege = new CardDesign("knight_siege_tomorrow", upgraded);
    Check(siege.Cost == 1 && siege.Amount("nextEnergy") == 2 && siege.Amount("nextBlock") == (upgraded ? 20 : 15), "Siege Tomorrow upgrades delayed Block only");
    var comet = new CardDesign("mage_comet_calendar", upgraded);
    Check(comet.Cost == 1 && comet.Amount("nextEnergy") == 2 && comet.Amount("nextDraw") == (upgraded ? 4 : 3), "Comet Calendar upgrades delayed draw only");
    var mantle = new CardDesign("mage_astral_mantle", upgraded);
    Check(mantle.Cost == 1 && mantle.Magic == 1 && mantle.Innate == upgraded, "Astral Mantle upgrades to Innate without doubling permanent Block");
}
Check(Design.Rows("cards").Where(c => c.Number("hits") > 1).All(c => c.Number("upgradeDamage") <= 1), "Multi-hit upgrade budget");
// 1.0.82 upgrade review: these upgrades change the card rather than add a flat number.
foreach (var (multiId, baseHits) in new[] { ("knight_grand_melee", 1), ("mage_arcane_missile", 3),
    ("ranger_rapid_fire", 3), ("ranger_pursuit_volley", 2), ("ranger_storm_of_arrows", 1),
    })
{
    var plain = new CardDesign(multiId); var plus = new CardDesign(multiId, true);
    Check(plain.Hits == baseHits && plus.Hits == baseHits + 1 && plus.Damage == plain.Damage && plus.Rules().Contains($"{plus.HitsText} times"), multiId + " upgrades with an extra hit");
}
// 3.0.1: X-cost cards match their old fixed-cost versions at X = 3.
foreach (var (xId, xHits, hits, plusHits, damage, text) in new[] { ("knight_grand_melee", 1, 1, 2, 4, "X+1"), ("mage_grand_incantation", 2, 2, 2, 3, "2X+2"), ("ranger_storm_of_arrows", 1, 1, 2, 3, "X+1") })
{
    var plain = new CardDesign(xId); var plus = new CardDesign(xId, true);
    Check(plain.XCost && plain.Row.Number("cost") == 0 && plain.XHits == xHits && plain.Hits == hits && plus.Hits == plusHits && plain.Damage == damage && plain.Rules().Contains(text + " times"), xId + " is an X-cost multi-hit");
}
Check(new CardDesign("mage_grand_incantation", true).Damage == 4 && new CardDesign("mage_grand_incantation", true).Rules().Contains("2X+2 times"), "Grand Incantation upgrades its damage");
Check(Design.Get("cards", "ranger_storm_of_arrows").Text("name") == "Grand Barrage", "Storm of Arrows is now Grand Barrage");
var cleanArmor = new CardDesign("knight_clean_armor"); var cleanArmorPlus = new CardDesign("knight_clean_armor", true);
Check(cleanArmor.XCost && cleanArmor.Block == 4 && cleanArmorPlus.Block == 5 && cleanArmor.Row.Text("special") == "cleanse_x" && cleanArmor.Rules().Contains("Gain {Block} Block X times.") && cleanArmor.Rules().Contains("Remove X random debuffs"), "Clean Armor is X cost: 4 Block (5 upgraded) and 1 random debuff per X");
Check(cleanArmor.Rules(classId: "ranger").EndsWith("Gain 3 Vigor.") && cleanArmorPlus.ReactionAmount("ranger") == 3 && !cleanArmor.Rules().Contains("Draw"), "Clean Armor gives a Ranger 3 Vigor instead of a card");
Check(Design.Rows("cards").Count(c => new CardDesign(c.Text("id")).XCost) == 4, "Exactly four X-cost cards");
// 1.0.84: these upgrades add per-hit damage, Block or Poison instead of a hit.
foreach (var (sameHitsId, hits) in new[] { ("knight_twin_cut", 2), ("ranger_razor_fletching", 2), ("knight_meteor_hammer", 3), ("mage_starfall", 3), ("volley", 3), ("ranger_ricochet", 4), ("knight_sword_dance", 3) })
    Check(new CardDesign(sameHitsId).Hits == hits && new CardDesign(sameHitsId, true).Hits == hits, sameHitsId + " keeps its hit count when upgraded");
// 2.0.13: Twin Cut trades its Block for a Wound and upgrades per-hit damage.
Check(new CardDesign("knight_twin_cut").Damage == 4 && new CardDesign("knight_twin_cut", true).Damage == 5 && new CardDesign("knight_twin_cut", true).Block == 0
    && new CardDesign("knight_twin_cut").Row.Text("special") == "wounds" && new CardDesign("knight_twin_cut", true).SpecialAmount == 1, "Twin Cut upgrades per-hit damage and shuffles a Wound");
Check(new CardDesign("knight_meteor_hammer", true).Damage == new CardDesign("knight_meteor_hammer").Damage + 1 && new CardDesign("mage_starfall", true).Damage == new CardDesign("mage_starfall").Damage + 1, "Meteor Hammer and Starfall upgrade per-hit damage");
Check(new CardDesign("knight_sword_dance", true).Damage == new CardDesign("knight_sword_dance").Damage + 1, "Sword Dance upgrades per-hit damage");
// 2.0.10: per-hit boosts already scale multi-hit, so Volley and Ricochet upgrade damage, not hits.
Check(new CardDesign("volley").Damage == 3 && new CardDesign("volley", true).Damage == 4 && new CardDesign("ranger_ricochet").Damage == 2 && new CardDesign("ranger_ricochet", true).Damage == 3, "Arrow for Arrow and Ricochet upgrade per-hit damage");
Check(new CardDesign("generations").Ethereal && !new CardDesign("generations", true).Ethereal && new CardDesign("generations").Cost == 3 && new CardDesign("generations", true).Cost == 3, "Generations is Ethereal at cost 3; the upgrade drops Ethereal");
Check(new CardDesign("knight_merciless").Exhaust && new CardDesign("knight_merciless", true).Exhaust && new CardDesign("knight_merciless", true).Damage == new CardDesign("knight_merciless").Damage + 3, "Merciless keeps Exhaust and upgrades damage");
foreach (var exhaustId in new[] { "knight_double_guard" })
    Check(new CardDesign(exhaustId).Exhaust && !new CardDesign(exhaustId, true).Exhaust && new CardDesign(exhaustId, true).Cost == new CardDesign(exhaustId).Cost, exhaustId + " stops Exhausting when upgraded");
Check(new CardDesign("knight_royal_execution", true).Damage == 26 && !new CardDesign("knight_royal_execution", true).Retain, "Royal Execution upgrades its damage");
Check(new CardDesign("mage_rune_storm").Power == "rune_storm" && new CardDesign("mage_rune_storm", true).Power == "rune_storm_plus" && new CardDesign("mage_rune_storm", true).Magic == 6
    && new CardDesign("mage_rune_storm").Rules() == "Every 4 cards played in a turn, deal 6 damage to ALL enemies."
    && new CardDesign("mage_rune_storm", true).Rules() == "Every 3 cards played in a turn, deal 6 damage to ALL enemies.", "Rune Storm triggers every 4 cards and upgrades to every 3");
Check(new CardDesign("mage_kindle", true).Block == 2 && new CardDesign("mage_kindle", true).SpecialAmount == 2, "Kindle upgrades to two Arcane Charges");
Check(new CardDesign("ranger_empty_quiver", true).Block == 5 && new CardDesign("ranger_empty_quiver", true).Rules().EndsWith("draw that many cards plus 1.")
    && new CardDesign("ranger_empty_quiver").Rules().EndsWith("draw that many cards."), "Empty Quiver upgrades to draw one extra card");
foreach (var (perSkillId, perSkill) in new[] { ("knight_pommel_knock", 2) })
    Check(new CardDesign(perSkillId, true).Damage == new CardDesign(perSkillId).Damage && new CardDesign(perSkillId).SpecialAmount == perSkill
        && new CardDesign(perSkillId, true).SpecialAmount == perSkill + 1, perSkillId + " upgrades its per-Discipline effect, not its base damage");
Check(new CardDesign("knight_unbroken_wall", true).Block == 26 && new CardDesign("knight_unbroken_wall", true).SpecialAmount == 2 && !new CardDesign("knight_unbroken_wall", true).Retain, "Unbroken Wall upgrades its Block and Discipline");
// 2.0.18 Discipline rework and Hunter Rhythm payoffs.
foreach (var (disciplineId, phrase) in new[] {
    ("fortify", "If you have no Discipline, gain 1 Discipline."), ("knight_shield_drill", "Gain 1 Discipline."),
    ("knight_tower_guard", "If you already have Block, gain 1 Discipline."), ("knight_unbroken_wall", "Gain 1 Discipline."),
    ("knight_grit_teeth", "enemy damage removes only 1 Discipline."), ("knight_pommel_knock", "for each Discipline."),
    ("knight_royal_execution", "Costs 1 less for each Discipline."), ("challenge", "Lose all Discipline."),
    ("ranger_barbed_arrow", "If this triggers Hunter Rhythm, apply 3 more Poison."),
    ("ranger_hooked_arrow", "or 1 more if this triggers Hunter Rhythm."), ("ranger_patient_hunter", "Next turn, Hunter Rhythm starts with 1 Attack counted.") })
    Check(new CardDesign(disciplineId).Rules().Contains(phrase), disciplineId + " reads: " + phrase);
Check(!new CardDesign("knight_tower_guard").Exhaust && new CardDesign("knight_tower_guard").Amount("strength") == 0, "Tower Guard no longer Exhausts or grants Strength");
Check(new CardDesign("ranger_patient_hunter").Amount("nextDraw") == 0 && new CardDesign("ranger_patient_hunter").Amount("vigor") == 5, "Patient Hunter keeps Vigor and primes Hunter Rhythm instead of drawing");
Check(new CardDesign("ranger_perch_discipline").Row.Text("name") == "Patient Perch", "Perch Discipline is renamed Patient Perch");
Check(Design.Get("class_mechanics", "knight").Text("name") == "Discipline" && !Design.Get("classes", "knight").Text("summary").Contains("Counterguard"), "Knight mechanic is Discipline");
Check(new CardDesign("crown_breaker").Damage == 14 && new CardDesign("crown_breaker", true).Damage == 18 && !new CardDesign("crown_breaker", true).Retain, "Crown Breaker upgrades its damage");
// Retain rework: only Stored Ember and Crystal Seed keep the keyword among pool cards; Time Pocket Retains the hand.
Check(Design.Rows("card_pools").Select(r => r.Text("cardId")).Distinct().Where(id => new CardDesign(id, true).Retain || new CardDesign(id).Retain).Order().SequenceEqual(new[] { "mage_crystal_seed", "mage_stored_ember" }), "Only two pool cards Retain themselves");
foreach (var (reworkId, normal, plus) in new[] {
    ("mage_memory_prism", "Return a card from your discard pile to your hand. If it is a Skill, gain 4 Block. If it is an Attack, gain 4 Vigor.", "Return a card from your discard pile to your hand. If it is a Skill, gain 6 Block. If it is an Attack, gain 6 Vigor."),
    ("mage_eternal_bookmark", "Choose a card in your hand. At the start of each turn, return it to your hand from your draw or discard pile.", "Choose a card in your hand. At the start of each turn, return it to your hand from your draw or discard pile."),
    ("hearth_memory", "At the end of your turn, gain 1 Block for each card left in your hand.", "At the end of your turn, gain 2 Block for each card left in your hand."),
    ("knight_sword_dance", "Deal {Damage} damage 3 times.\nHits once more if you have 2 or more Discipline.", "Deal {Damage} damage 3 times.\nHits once more if you have 2 or more Discipline."),
    ("knight_patient_riposte", "Deal {Damage} damage.\nDeal 6 additional damage if you have lost no HP to enemies since your last turn.", "Deal {Damage} damage.\nDeal 8 additional damage if you have lost no HP to enemies since your last turn."),
    ("mage_ember_dart", "Deal {Damage} damage.\nIf you have 2 or more Arcane Charges, deal 3 additional damage.", "Deal {Damage} damage.\nIf you have 2 or more Arcane Charges, deal 4 additional damage."),
    ("mage_rewrite", "Transform a card in your hand into a random Mage card for this combat. It costs 0 this turn.", "Transform a card in your hand into a random upgraded Mage card for this combat. It costs 0 this turn."),
    ("ranger_hidden_knife", "Deal {Damage} damage.\nWhen discarded during your turn, deal 4 damage to a random enemy.", "Deal {Damage} damage.\nWhen discarded during your turn, deal 6 damage to a random enemy."),
    ("ranger_reposition", "Gain {Block} Block.\nNext turn, gain 1 Energy.\nDiscard 1 card(s).", "Gain {Block} Block.\nNext turn, gain 1 Energy.\nDiscard 1 card(s)."),
    ("knight_reforge", "Gain {Block} Block.\nExhaust a card from your hand. If you do, Upgrade a card in your hand for this combat.", "Gain {Block} Block.\nExhaust a card from your hand. If you do, Upgrade a card in your hand for this combat."),
    ("heirloom_blade", "Deal {Damage} damage.\nWhenever you defeat an Elite or Boss, this permanently gains 1 damage.", "Deal {Damage} damage.\nWhenever you defeat an Elite or Boss, this permanently gains 2 damage."),
    ("ranger_tracking_rhythm", "Every second Attack you play each turn grants 3 Vigor. At the end of your turn, lose it if unused.", "Every second Attack you play each turn grants 4 Vigor. At the end of your turn, lose it if unused."),
    ("reservoir", "Overload deals 75% more damage instead of 50% more. Each additional copy played adds 25%.", "Overload deals 75% more damage instead of 50% more. Each additional copy played adds 25%."),
    ("mage_transmutation", "Transform up to 2 cards in your hand into random Mage cards for this combat. They cost 0 this turn.", "Transform up to 2 cards in your hand into random Mage cards for this combat. They cost 0 this turn."),
    ("meditate", "Draw 2 card(s).\nGain 1 energy.", "Draw 2 card(s).\nGain 2 energy."),
    ("knight_bloodied_blade", "Deal {Damage} damage.\nLose 2 HP.\nDeal 2 additional damage for each time you lost HP from a card this combat.", "Deal {Damage} damage.\nLose 2 HP.\nDeal 2 additional damage for each time you lost HP from a card this combat."),
    ("mage_celestial_spear", "Deal {Damage} damage.\nDeal 2 additional damage for each Skill played this combat.", "Deal {Damage} damage.\nDeal 2 additional damage for each Skill played this combat."),
    ("ranger_poison_tip", "Choose an Attack in your hand. For the rest of combat, it applies 4 Poison to each enemy it hits.", "Choose an Attack in your hand. For the rest of combat, it applies 6 Poison to each enemy it hits."),
    ("study", "After you play this in 3 combats, Upgrade a random card in your deck, then remove this from your deck.", "After you play this in 3 combats, choose a card in your deck to Upgrade, then remove this from your deck."),
    ("knight_battle_meditation", "Gain 4 vigor.\nScry 3.", "Gain 6 vigor.\nScry 5."),
    ("mage_rune_detonation", "Deal {Damage} damage.\nIf this Overloads, gain 1 Energy.", "Deal {Damage} damage.\nIf this Overloads, gain 1 Energy."),
    ("mage_warding_verse", "Gain {Block} Block.\nGain 3 more Block if you have played 2 other Skills this turn.", "Gain {Block} Block.\nGain 3 more Block if you have played 2 other Skills this turn."),
    ("mage_geode_ward", "Gain {Block} Block.\nCosts 1 less if you Overloaded this turn.", "Gain {Block} Block.\nCosts 1 less if you Overloaded this turn."),
    ("mage_sun_in_a_bottle", "Deal {Damage} damage to ALL enemies.\nDeal 6 additional damage for each time you Overloaded this combat.", "Deal {Damage} damage to ALL enemies.\nDeal 7 additional damage for each time you Overloaded this combat."),
    ("mage_hourglass", "Choose a card in your hand. Reduce its cost by 2 this turn.", "Choose a card in your hand. Reduce its cost by 2 this turn. Draw 1 card."),
    ("mage_tower_library", "The first card you play each turn that costs 2 or more costs 1 less.", "The first card you play each turn that costs 2 or more costs 1 less."),
    ("ranger_ambush", "Deal {Damage} damage.\nAt the end of your turn, if this was the only Attack you played, gain 5 Block.", "Deal {Damage} damage.\nAt the end of your turn, if this was the only Attack you played, gain 8 Block."),
    ("ranger_watch_the_wind", "Gain {Block} Block.\nWhen discarded during your turn, gain 3 Block.", "Gain {Block} Block.\nWhen discarded during your turn, gain 4 Block."),
    ("volley", "Deal {Damage} damage 3 times.\nGain Block equal to half the damage the target intends to deal.", "Deal {Damage} damage 3 times.\nGain Block equal to half the damage the target intends to deal."),
    ("ranger_forest_oracle", "Whenever you discard a card during your turn, gain 3 Block.", "Whenever you discard a card during your turn, gain 4 Block."),
    ("ranger_venom_reserve", "Apply 4 poison.\nWhen discarded during your turn, apply 4 Poison to a random enemy.", "Apply 6 poison.\nWhen discarded during your turn, apply 6 Poison to a random enemy."),
    ("mage_book_of_embers", "Whenever you Overload, apply 1 Weak to ALL enemies.", "Whenever you Overload, apply 2 Weak to ALL enemies."),
    ("knight_bulwark", "Whenever you lose HP from a card, gain 4 Block.", "Whenever you lose HP from a card, gain 6 Block."),
    ("mage_moonstone_lance", "Deal {Damage} damage.\nIf this Overloads, apply 2 Vulnerable.", "Deal {Damage} damage.\nIf this Overloads, apply 3 Vulnerable."),
    ("ranger_spring_nock", "Deal {Damage} damage.\nWhen discarded during your turn, your next Attack this turn that costs 1 or less is played twice.", "Deal {Damage} damage.\nWhen discarded during your turn, your next Attack this turn that costs 1 or less is played twice."),
    ("ranger_light_pack", "The first time you discard a card each turn, gain 5 Block.", "The first time you discard a card each turn, gain 7 Block."),
    ("ranger_scattershot", "Deal {Damage} damage to ALL enemies.\nWhen discarded during your turn, deal 3 damage to ALL enemies.", "Deal {Damage} damage to ALL enemies.\nWhen discarded during your turn, deal 5 damage to ALL enemies."),
    ("ranger_black_arrow", "Deal {Damage} damage.\nApply 3 poison.\nApply 2 more Poison for each card you discarded this turn, counting up to 3 cards.", "Deal {Damage} damage.\nApply 4 poison.\nApply 2 more Poison for each card you discarded this turn, counting up to 3 cards."),
    ("ranger_serpent_oil", "Apply 5 poison.\nDouble Poison on the target.", "Apply 8 poison.\nDouble Poison on the target."),
    ("ranger_perch_discipline", "At the end of your turn, if you played 2 or fewer Attacks, gain 1 Energy next turn.", "At the end of your turn, if you played 2 or fewer Attacks, gain 1 Energy next turn."),
    ("ranger_endless_hunt", "Hunter Rhythm triggers every second Attack instead of every third.", "Hunter Rhythm triggers every second Attack instead of every third.") })
{
    Check(new CardDesign(reworkId).Rules() == normal, reworkId + " text: " + new CardDesign(reworkId).Rules());
    Check(new CardDesign(reworkId, true).Rules() == plus, reworkId + "+ text: " + new CardDesign(reworkId, true).Rules());
}
Check(new CardDesign("mage_memory_prism").Rules(specialBlock: "7").Contains("gain 7 Block") && new CardDesign("mage_memory_prism").Rules(specialBlock: "7").Contains("gain 4 Vigor"), "Memory Prism Block modifiers do not change its Vigor");
// 2.0.13 Hex Rune: Weak per Skill played this turn; the upgrade adds damage.
Check(new CardDesign("mage_venom_rune").Row.Text("name") == "Hex Rune" && new CardDesign("mage_venom_rune").Row.Text("special") == "skill_weak" && new CardDesign("mage_venom_rune").Amount("poison") == 0
    && new CardDesign("mage_venom_rune", true).SpecialAmount == new CardDesign("mage_venom_rune").SpecialAmount && new CardDesign("mage_venom_rune", true).Damage == new CardDesign("mage_venom_rune").Damage + 2, "Hex Rune applies Weak per Skill and upgrades its damage");
foreach (var innateId in new[] { "knight_bloodfire_mantle", "ranger_owl_watch" })
    Check(new CardDesign(innateId, true).Innate && !new CardDesign(innateId).Innate, innateId + " upgrades to Innate");
foreach (var (sameMagicId, raise) in new[] { ("ranger_forest_oracle", 1), ("ranger_venom_eclipse", 3), ("knight_bloodfire_mantle", 2), ("ranger_owl_watch", 1) })
    Check(new CardDesign(sameMagicId, true).Magic == new CardDesign(sameMagicId).Magic + raise, sameMagicId + " upgrade raises its payoff by " + raise);
Check(new CardDesign("ranger_trail_reset", true).Rules().EndsWith("draw that many cards."), "Other hand exchanges keep their exact redraw");
// Recovery text must correspond to a non-empty native selection at both levels.
foreach (var row in Design.Rows("cards").Where(r => r.Text("special") is "exhume" or "retrieve" or "rhythm_retrieve" or "exhume_next_turn" or "exhume_attack"))
foreach (var upgraded in new[] { false, true })
    Check(new CardDesign(row.Text("id"), upgraded).SpecialAmount > 0, row.Text("id") + " recovery selects at least one card");
foreach (var upgraded in new[] { false, true })
{
    var quiver = new CardDesign("ranger_second_quiver", upgraded);
    var meditate = new CardDesign("meditate", upgraded);
    Check(meditate.Cost==0&&meditate.Amount("draw")==2&&meditate.Amount("energy")== (upgraded?2:1),"Meditate matches Adrenaline");
    Check(quiver.Cost==0&&quiver.Amount("draw")==0&&quiver.Amount("energy")==0&&quiver.Row.Text("special")=="reload_attacks"&&quiver.SpecialAmount==(upgraded?3:2),"Second Quiver is free selective Attack recovery, distinct from Meditate");
    var reading = new CardDesign("mage_ash_reading", upgraded);
    Check(reading.Cost == 0 && reading.Amount("hpLoss") == 0 && reading.Row.Flag("exhaust") && reading.SpecialAmount == 1, "Free positive-draw Ash Reading is single use and exhausts fuel");
    var prophecy = new CardDesign("mage_returned_prophecy", upgraded);
    var vault = new CardDesign("knight_arms_vault", upgraded);
    Check(prophecy.Cost==(upgraded?0:1)&&vault.Cost==1&&prophecy.Amount("draw")==0&&prophecy.Row.Text("special")=="exhume_next_turn"&&prophecy.SpecialAmount==1,"Prophecy delays a free recovery and upgrades its cost instead of duplicating Arms Vault draw");
    var manaShield = new CardDesign("mage_mana_shield", upgraded);
    Check(manaShield.Cost == 1 && manaShield.Block == (upgraded ? 3 : 1) && manaShield.Row.Text("special") == "charge_block" && manaShield.SpecialAmount == 2 && manaShield.Amount("nextEnergy") == 1 && manaShield.Amount("draw") == 0,
        "Mana Shield trades base Block for 2 per Arcane Charge and keeps 1 delayed Energy");
    // 2.0.18 class mechanic deepening.
    var deepened = new (string, string, int)[] {
        ("shieldwall","discipline_block",1),("knight_last_stand","discipline_bulwark",3),("knight_measured_cut","discipline_cut_draw",1),("knight_tactical_pause","discipline_gain",1),
        ("ranger_trail_sense","rhythm_step",1),("ranger_deadeye","rhythm_vulnerable_first",0),("ranger_running_shot","rhythm_energy",1),("ranger_crippling_bolt","vulnerable_bonus",4),
        ("mage_conduit_lance","flow_hits",2),("mage_mystic_echo","flow_cycle",upgraded?3:2),("mage_arcane_refill","flow_reset",0) };
    foreach (var (deepId, deepSpecial, deepAmount) in deepened) { var deep = new CardDesign(deepId, upgraded); Check(deep.Row.Text("special") == deepSpecial && deep.SpecialAmount == deepAmount, $"{deepId} uses {deepSpecial} {deepAmount} (got {deep.Row.Text("special")} {deep.SpecialAmount})"); }
    var valor = new CardDesign("valor", upgraded);
    Check(valor.Power == "valor_energy" && valor.Magic == 1 && valor.Amount("strength") == 0 && valor.Cost == (upgraded ? 0 : 1), "Valor grants Energy at 3+ Discipline instead of Strength");
    Check(new CardDesign("shieldwall", upgraded).Block == (upgraded ? 10 : 8) && new CardDesign("knight_last_stand", upgraded).Block == (upgraded ? 8 : 6), "Discipline Block cards lower base Block");
    Check(new CardDesign("mage_conduit_lance", upgraded).Hits == 4 && new CardDesign("ranger_crippling_bolt", upgraded).Damage >= 10 && new CardDesign("mage_arcane_refill", upgraded).Amount("draw") == (upgraded ? 3 : 2), "Lance, Crippling Bolt and Arcane Refill base values");
    var doubleShot = new CardDesign("double", upgraded);
    Check(doubleShot.Cost == 0 && doubleShot.Damage == (upgraded ? 2 : 1) && doubleShot.Hits == 2,
        "Double Shot is a free 2-hit enabler at 1 (2 upgraded) base damage");
    var thesis = new CardDesign("mage_grand_thesis", upgraded);
    Check(thesis.Cost == 1 && thesis.Row.Flag("exhaust") && thesis.SpecialAmount == 1 &&
        thesis.Amount("draw") == 2 && thesis.Amount("nextEnergy") == (upgraded ? 2 : 1),
        "Flurry of Notes upgrades delayed Energy only");
    var notes=new CardDesign("mage_spell_notes",upgraded);
    Check(notes.Cost==1&&!notes.Retain&&notes.SpecialAmount==2&&notes.Rules().Contains(upgraded?"Shuffle 2 upgraded copies":"Shuffle 2 copies of it"),"Spell Notes copies a card twice, upgraded copies when upgraded");
    var ransom = new CardDesign("knight_king_s_ransom", upgraded);
    Check(ransom.Amount("strength") == (upgraded ? 3 : 2) && ransom.Amount("dexterity") == 1 && !ransom.Exhaust,
        "King's Ransom upgrades Strength independently of Dexterity");
}
foreach (var row in Design.Rows("cards").Where(r => r.Text("special") is "exhume" or "exhume_next_turn" or "exhume_attack"))
    Check(!new CardDesign(row.Text("id")).RecoverableFromExhaust, row.Text("id") + " cannot participate in discounted recovery cycles");
Check(new CardDesign("mage_guard").RecoverableFromExhaust && new CardDesign("mage_memory_prism").RecoverableFromExhaust, "Recovery restriction preserves ordinary cards and discard recovery");
foreach(var card in new[]{"mage_memory_prism","ranger_hooked_arrow","ranger_second_quiver"})
    Check(!new CardDesign(card).Rules().Contains("Cannot return"),card+" returns any card");
foreach (var upgraded in new[] {false,true})
{
    var secondWind=new CardDesign("knight_second_wind",upgraded);
    Check(secondWind.Cost==1&&secondWind.Block==9&&secondWind.SpecialAmount==(upgraded?2:1)&&secondWind.Rules().EndsWith(upgraded?"Exhaust up to 2 cards from your hand.":"Exhaust 1 card(s) from your hand."),"Second Wind needs one fuel card; its upgrade may exhaust up to two");
    var familiar=new CardDesign("mage_rune_familiar",upgraded);
    Check(familiar.Cost==1&&familiar.Magic==(upgraded?2:1),"Rune Familiar upgrade improves payoff rather than repairing cost");
    var vigil=new CardDesign("ranger_long_vigil",upgraded);
    Check(vigil.Cost==2&&vigil.Damage==(upgraded?15:12)&&vigil.SpecialAmount==(upgraded?7:6)&&vigil.Row.Text("special")=="rhythm_memory","Long Vigil grows with Hunter Rhythm");
    Check(new CardDesign("ranger_poison_tip",upgraded) is {Cost:1,Exhaust:true} tip&&tip.SpecialAmount==(upgraded?6:4)&&tip.Row.Text("rarity")=="UNCOMMON"&&new CardDesign("ranger_double_dose").Row.Text("rarity")=="COMMON","Poison Tip tips one Attack for the combat; Double Dose is the common Poison Skill");
    // 2.0.13: Toxic Cloud became Withering Cloud, a Mage Vulnerable setup.
    var cloud=new CardDesign("mage_toxic_cloud",upgraded);
    Check(cloud.Row.Text("name")=="Withering Cloud"&&cloud.Cost==1&&cloud.Row.Flag("aoe")&&!cloud.Row.Flag("exhaust")&&cloud.Amount("poison")==0&&cloud.Amount("vulnerable")==(upgraded?2:1)&&cloud.Row.Text("special")=="charge_vulnerable"&&cloud.SpecialAmount==1
        &&cloud.Rules().EndsWith("Apply 1 additional Vulnerable for each Arcane Charge you have, up to 2."),"Withering Cloud applies Vulnerable that scales with Arcane Charges");
    var soulfire=new CardDesign("mage_soulfire",upgraded);
    Check(soulfire.Cost==2&&soulfire.Damage==(upgraded?15:13)&&soulfire.Amount("poison")==0&&soulfire.Row.Text("special")=="hex_bonus"&&soulfire.SpecialAmount==8&&soulfire.Rules().Contains("Deal 8 additional damage if the target is Weak or Vulnerable."),"Soulfire pays off Weak or Vulnerable");
    var harness=new CardDesign("knight_heavy_harness",upgraded);
    Check(harness.Cost==1&&harness.Block==(upgraded?16:13)&&harness.Row.Text("special")=="wounds"&&harness.SpecialAmount==2,"Heavy Harness always shuffles 2 Wounds; its upgrade adds Block");
    var resolve=new CardDesign("knight_iron_resolve",upgraded);
    Check(resolve.Cost==1&&resolve.Block==0&&resolve.Amount("draw")==(upgraded?4:3)&&resolve.Row.Text("special")=="wounds"&&resolve.SpecialAmount==1,"Iron Resolve draws for a Wound");
    var blade=new CardDesign("knight_bloodied_blade",upgraded);
    Check(blade.Cost==0&&blade.Amount("hpLoss")==2&&blade.Row.Text("special")=="blood_scaling"&&blade.SpecialAmount==2,"Bloodied Blade scales with HP lost from cards");
    var mantle=new CardDesign("knight_bloodfire_mantle",upgraded);
    Check(mantle.Row.Text("power")=="bloodfire"&&mantle.Magic==(upgraded?6:4)&&mantle.Rules().Contains($"Whenever you lose HP from a card, deal {mantle.Magic} damage to ALL enemies."),"Bloodfire Mantle pays off HP lost from cards");
}
foreach (var traitId in new[] { "nocolor", "oldyellowtint", "colortrails", "fmffan" }) Check(Design.Get("traits", traitId).Number("goldBonus") == 0, "No free crown bonus: " + traitId);
foreach(var upgraded in new[]{false,true}){
    var nativeBludgeon=upgraded?42:32;
    var execution=new CardDesign("knight_royal_execution",upgraded);
    var spear=new CardDesign("mage_celestial_spear",upgraded);
    Check(execution.Cost==3&&execution.Damage<nativeBludgeon&&execution.SpecialAmount==50&&execution.Damage*(100+execution.SpecialAmount)/100>execution.Damage,"Royal Execution remains below native unconditional budget and rewards its health condition");
    Check(spear.Cost==3&&spear.Damage==(upgraded?28:20)&&spear.Row.Flag("exhaust")&&spear.Row.Text("special")=="skill_memory"&&spear.SpecialAmount==2,
        "Celestial Spear is a single-use finisher that grows with every Skill this combat");
    var cascade=new CardDesign("ranger_arrow_cascade",upgraded);
    Check(cascade.Row.Flag("aoe")&&cascade.Row.Flag("exhaust")&&cascade.SpecialAmount<6&&cascade.Row.Number("damage")==0,"Arrow Cascade retains setup and single-use limits below native Finisher's per-attack base");
    var lineage=new CardDesign("lineage_strike",upgraded);var motto=new CardDesign("family_motto",upgraded);
    Check(lineage.Cost==1&&lineage.Damage==(upgraded?9:6)&&lineage.Row.Text("special")=="power_damage"&&lineage.SpecialAmount==3,
        "Lineage Strike always costs Energy and scales with Powers played");
    Check(motto.Cost==0&&motto.Amount("draw")==1&&motto.Innate==upgraded,"Family Motto upgrade adds Innate, not extra draw");
    var flurry=new CardDesign("ranger_finishing_flurry",upgraded);
    Check(cascade.Row.Text("special")=="chain_volley"&&flurry.Row.Text("special")=="chain_damage"&&cascade.Row.Text("rarity")=="RARE"&&flurry.Row.Text("rarity")=="UNCOMMON",
        "Arrow Cascade hits separately per Attack, unlike Finishing Flurry's single aggregate hit");
}
var oldManor = new FamilyProfile { manorRules = 0, crowns = 5, manor = new() { ["smith"] = 3, ["armory"] = 3, ["garden"] = 4 } };
Check(oldManor.ConvertManor() && oldManor.RefundRetiredLevels() && oldManor.crowns == 965, "Refund retired levels at their original purchase prices");
Check(oldManor.Bonus("strength") == 2 && oldManor.Bonus("dexterity") == 2 && oldManor.Level("garden") == 4, "Retuned manor stats");
Check(!oldManor.ConvertManor() && !oldManor.RefundRetiredLevels() && oldManor.crowns == 965, "Refund migration is idempotent");
foreach (var (libraryWas, gardenWas, libraryNow, gardenNow, crownsBack, told) in new[] { (0, 0, 0, 0, 0, false), (1, 0, 4, 0, 0, true), (0, 1, 0, 1, 5, true), (0, 2, 0, 4, 0, true), (1, 2, 4, 4, 0, true), (1, 1, 4, 1, 5, true) })
{
    var converted = new FamilyProfile { manorRules = 0, crowns = 100, manor = new() { ["library"] = libraryWas, ["garden"] = gardenWas } };
    Check(converted.ConvertManor() && converted.Level("library") == libraryNow && converted.Level("garden") == gardenNow && converted.crowns == 100 + crownsBack && converted.manorNotice == told && !converted.ConvertManor(),
        $"Converting Library {libraryWas} and Garden {gardenWas}");
}
{
    int[] Prices(string building) => Enumerable.Range(0, Design.Get("manor", building).Number("maxLevel")).Select(level => new FamilyProfile { manor = new() { [building] = level } }.Cost(Design.Get("manor", building))).ToArray();
    Check(Prices("library").SequenceEqual([30, 55, 80, 110]) && Prices("garden").SequenceEqual([15, 30, 45, 70]) && Design.Rows("manor").Sum(r => Prices(r.Text("id")).Sum()) == 2192, "Library and Garden cost what they did before, split over 4 levels");
    Check(Enumerable.Range(0, 5).Select(FamilyProfile.BonusInterval).SequenceEqual([0, 5, 4, 3, 2]), "Each level brings the bonus one turn or fight sooner");
}
var maxTraitTreasury = new FamilyProfile { selected = new() { classId = "knight", traits = ["onehitdeath", "cantattack"] }, manor = new() { ["vault"] = 4 } };
var treasuryRun = maxTraitTreasury.Begin(1);
Check(maxTraitTreasury.Settle(treasuryRun.id, 20, 100, false) == 237, "Fragile and Pacifist stack before Treasury, rounding once");
var ordinaryTreasury = new FamilyProfile { selected = new() { classId = "knight", traits = [] }, manor = new() { ["vault"] = 4 } };
var ordinaryTreasuryRun = ordinaryTreasury.Begin(1);
Check(ordinaryTreasury.Settle(ordinaryTreasuryRun.id, 20, 100, false) == 52, "Treasury remains useful without trait bonuses");
// Previously inert traits now expose explicit bounded gameplay effects.
foreach (var (adaptedId,effect,amount,hp) in new[] {
    ("enemyknockedfar","first_attack_weak",1,0), ("fart","opening_weak",1,0), ("fmffan","first_skill_block",2,0),
    ("mushroomgrow","first_hurt_block",3,-6), ("projectilesnowalls","first_attack_shred",3,-6),
    ("mapreveal","opening_draw_energy",1,0) })
{
    var trait = Design.Get("traits",adaptedId);
    Check(trait.Text("effect") == effect && trait.Number("amount") == amount, adaptedId + " explicit gameplay effect");
    Check(trait.Number("hp") == hp && !trait.Text("summary").Contains("no equivalent"), adaptedId + " documented drawback");
}
foreach (var gene in Design.Rows("starter_genes").Where(g => g.Text("id") != "cantattack"))
    Check(new[] { "damage", "block", "draw", "heal", "poison" }.All(key => gene.Number(key) == 0), "No overlapping starter bonuses: " + gene.Text("id"));
Check(Design.Get("traits", "revealallchests").Text("effect") == "treasure_gold" && Design.Get("traits", "bonuschestgold").Text("effect") == "treasure_gold", "Treasure traits reward treasure rooms");
Check(Design.Get("traits", "bounceterrain").Number("hp") == -12, "Clownanthropy retains a health drawback");
Check(Design.Get("traits", "nomanacap").Text("effect") == "overcharge", "Limitless energy carries combat risk");
foreach (var upgraded in new[] { false, true })
{
    var barrier = new CardDesign("flame", upgraded);
    Check(barrier.Row.Text("type") == "SKILL" && barrier.Damage == 0 && barrier.Block == (upgraded ? 7 : 5), "Flame Barrier is defensive");
    Check(barrier.Row.Text("power") == "flame_barrier" && barrier.Magic == (upgraded ? 3 : 2), "Flame Barrier retaliation");
    Check(barrier.Rules().Contains("this turn") && !barrier.Rules().Contains("Deal {Damage}"), "Flame Barrier text matches its effects");
}
foreach (var trait in traitIds)
foreach (var cls in new[] { "knight", "mage", "ranger" })
foreach (var card in Design.Get("decks", cls).List("cards").Distinct())
{
    var design = new CardDesign(card, true, [trait]);
    Check(design.Damage >= 0 && design.Block >= 0 && design.Rules().Length > 0, "Inherited starter " + trait + ": " + card);
}
var ordinaryPayout = new FamilyProfile { crowns = 1, selected = new FamilyProfile.Heir { classId="knight",traits=[] } };
var ordinaryRun = ordinaryPayout.Begin(1);
var ordinaryCrowns = ordinaryPayout.Settle(ordinaryRun.id,20,100,false);
var fragilePayout = new FamilyProfile { crowns = 1, selected = new() { classId = "knight", traits = ["onehitdeath"] } };
var fragileRun = fragilePayout.Begin(1);
Check(fragilePayout.Settle(fragileRun.id, 20, 100, false) == ordinaryCrowns * 3, "Fragile triples actual settlement crowns");
var heroPayout = new FamilyProfile { crowns = 1, selected = new FamilyProfile.Heir { classId="knight",traits=["megahealth"] } };
var heroRun = heroPayout.Begin(1);
Check(heroPayout.Settle(heroRun.id,20,100,false) == ordinaryCrowns * 2, "Hero Complex doubles actual settlement crowns");
Check(heroPayout.Settle(heroRun.id,20,100,false) == 0, "Hero Complex cannot settle twice");
var profile = new FamilyProfile();
for (var seed = 0; seed < 100; seed++)
{
    profile.GenerateOffers(seed);
    Check(profile.offers.Select(h => h.classId).Distinct().Count() == 3, "Class options");
    foreach (var heir in profile.offers) Check(FamilyProfile.Compatible(Design.Get("traits", heir.traits[0]), Design.Get("traits", heir.traits[1])), "Compatible traits");
}
profile.selected = new() { name = "Test", classId = "knight", traits = [] };
var run = profile.Begin(4);
Check(profile.Settle(run.id, 50, 200, true) == 153, "Victory payout includes the larger clear bonus");
Check(profile.Settle(run.id, 50, 200, true) == 0 && profile.generation == 1, "Idempotent settlement");
Check(profile.PreviewPurchases(["vitality", "smith", "garden"])?.crowns == 71, "A neutral clear can buy three distinct starter upgrades");
{ var banked = profile.crowns; profile.crowns = 19; Check(profile.PreviewPurchases(["vitality"]) is not null, "An early Act 1 loss (19 crowns) buys a first upgrade (#225)");
  profile.crowns = 57; Check(profile.PreviewPurchases(["vitality", "garden", "vault"])?.crowns == 5, "Three early losses buy three upgrades (#225)"); profile.crowns = banked; }
var directory = Path.Combine(Path.GetTempPath(), "SpireLegacy2Checks-" + Guid.NewGuid());
var path = Path.Combine(directory, "family.json");
var storyPath=Path.Combine(directory,"chronicle.json");freshStory.chronicle.read.Add("mage_lesson");freshStory.Save(storyPath);
var savedStory=FamilyProfile.Load(storyPath);
Check(savedStory.chronicle.unlocked.SetEquals(freshStory.chronicle.unlocked)&&savedStory.chronicle.read.Contains("mage_lesson")&&savedStory.chronicle.motto=="Open Trail"&&savedStory.chronicle.classes["mage"].wins==1,"Chronicle, read state, motto and class records survive reload");
var oldStoryPath=Path.Combine(directory,"pre-chronicle.json");
var oldStory=new FamilyProfile{family="Old House",generation=8,crowns=777,manor=new(){["smith"]=1},selected=new(){name="Old Heir",classId="mage",traits=[]}};
var oldStoryRun=oldStory.Begin(44);oldStoryRun.bonuses["hp"]=17;
var oldStoryJson=System.Text.Json.Nodes.JsonNode.Parse(JsonSerializer.Serialize(oldStory,FamilyProfile.JsonOptions))!;oldStoryJson.AsObject().Remove("chronicle");oldStoryJson["active"]!.AsObject().Remove("chronicleRelics");File.WriteAllText(oldStoryPath,oldStoryJson.ToJsonString());
var adoptedStory=FamilyProfile.Load(oldStoryPath);
Check(adoptedStory.family=="Old House"&&adoptedStory.crowns==777&&adoptedStory.Level("smith")==1&&adoptedStory.active!.id==oldStoryRun.id&&adoptedStory.active.bonuses["hp"]==17,"Old family and active bonuses preserved");
Check(adoptedStory.chronicle.unlocked.SetEquals(["founding","first_return","restoration"])&&adoptedStory.chronicle.classes.Count==0&&adoptedStory.active!.chronicleRelics.Count==0,"Truthful legacy migration cannot invent class feats or alter old run pools");
Check(!FamilyChronicle.Reconcile(adoptedStory)&&FamilyProfile.Load(oldStoryPath).crowns==777,"Repeated migration is idempotent");
profile.family = "Cape House"; profile.crowns = 1000; profile.Save(path);
var first = Design.Rows("manor").First(r => r.Text("requires") == "none");
var id = first.Text("id"); var price = profile.Cost(first);
Check(profile.PreviewPurchases([id])!.crowns == 1000 - price && profile.crowns == 1000 && profile.Level(id) == 0, "Staging cannot mutate");
Check(profile.CommitPurchases([id], path) && profile.crowns == 1000 - price && profile.Level(id) == 1, "Confirmed atomic purchase");
Check(profile.chronicle.unlocked.Contains("restoration")&&FamilyProfile.Load(path).chronicle.unlocked.Contains("restoration"),"Only confirmed upgrade unlocks restoration story");
Check(FamilyProfile.Load(path).family == "Cape House" && FamilyProfile.Load(path).Level(id) == 1, "Persist family and manor");
var snapshot = profile.crowns;
Directory.CreateDirectory(Path.Combine(directory, "blocked"));
try { profile.CommitPurchases([id], Path.Combine(directory, "blocked")); throw new Exception("Expected write failure"); } catch (IOException) { }
Check(profile.crowns == snapshot && profile.Level(id) == 1, "Failed save cannot spend crowns");
File.WriteAllText(path, "broken");
Check(FamilyProfile.Load(path).family == "Cape House", "Backup recovery");
var migrationPath = Path.Combine(directory, "legacy-manor.json");
var legacyProfile = new FamilyProfile { manorRules = 0, family = "Legacy Test", crowns = 5, manor = new() { ["smith"] = 3, ["armory"] = 3, ["garden"] = 4 } };
var legacyRun = legacyProfile.Begin(1);
legacyRun.manorRules = 0; legacyRun.bonuses["strength"] = 3; legacyRun.bonuses["heal"] = 4;
var legacyJson = System.Text.Json.Nodes.JsonNode.Parse(JsonSerializer.Serialize(legacyProfile, FamilyProfile.JsonOptions))!.AsObject();
foreach (var field in new[] { "manorRules", "manorNotice" }) legacyJson.Remove(field);
legacyJson["active"]!.AsObject().Remove("manorRules"); File.WriteAllText(migrationPath, legacyJson.ToJsonString()); // As older versions wrote it.
var migrated = FamilyProfile.Load(migrationPath);
Check(migrated.crowns == 965 && migrated.family == "Legacy Test" && migrated.Level("garden") == 4 && migrated.manorNotice, "Loading migrates and persists legacy manor refunds");
Check(migrated.active!.id == legacyRun.id && migrated.active.bonuses["strength"] == 3 && migrated.active.bonuses["heal"] == 4 && migrated.active.manorRules == 0, "Migration preserves an unfinished run's bonus snapshot");
Check(FamilyProfile.Load(migrationPath) is { crowns: 965, manorNotice: true } again && again.DismissManorNotice(migrationPath) && !FamilyProfile.Load(migrationPath).manorNotice, "Reload cannot award refunds again, and the notice shows until dismissed");
Inheritance.CurrentHeir = () => new() { classId = "mage", traits = ["vampire", "superhealer"] };
Check(Inheritance.Healing(FamilyProfile.GardenHeal + Inheritance.Stat("heal")) == 10, "Full Garden/Vampirism/Super Healer healing is reduced from 16 to 10");
Inheritance.CurrentHeir = () => new();
var isolatedRoot=Path.Combine(directory,"isolation");Directory.CreateDirectory(isolatedRoot);
Check(!TestIsolation.Validate(null,"personal",null,null),"Normal launches never enable testing");
Check(!TestIsolation.Validate("0","personal",null,null),"Explicit disabled test mode");
Check(TestIsolation.Validate("1","C:/User/SpireLegacy2PortLabOwned",Path.Combine(isolatedRoot,"family"),isolatedRoot),"Dedicated profile accepts child family directory");
foreach(var bad in new[]{"true","yes","2"}) {var rejected=false;try{TestIsolation.Validate(bad,"SpireLegacy2PortLab",Path.Combine(isolatedRoot,"child"),isolatedRoot);}catch(InvalidOperationException){rejected=true;}Check(rejected,"Invalid mode fails closed");}
foreach(var pair in new[]{("personal",Path.Combine(isolatedRoot,"child"),isolatedRoot),("SpireLegacy2PortLab",(string?)null,isolatedRoot),("SpireLegacy2PortLab",Path.Combine(isolatedRoot,"child"),(string?)null),("SpireLegacy2PortLab",isolatedRoot,isolatedRoot),("SpireLegacy2PortLab",Path.Combine(isolatedRoot,"..","outside"),isolatedRoot),("SpireLegacy2PortLab","relative",isolatedRoot)}) {
 var rejected=false;try{TestIsolation.Validate("1",pair.Item1,pair.Item2,pair.Item3);}catch(InvalidOperationException){rejected=true;}Check(rejected,"Unsafe test profile rejected before access");
}
var receiptPath=Path.Combine(directory,"receipts.txt");var receiptId=Guid.NewGuid().ToString("N");new TestRequestLedger().Claim(receiptId,receiptPath);
var replayRejected=false;try{new TestRequestLedger().Claim(receiptId,receiptPath);}catch(InvalidDataException){replayRejected=true;}Check(replayRejected,"Restart cannot replay a claimed mutation");
var originalDiagnostic=new InvalidOperationException("Original fixture",new ArgumentException("Inner fixture"));
var textDiagnostic=DiagnosticText.Describe(originalDiagnostic,()=>throw new FileNotFoundException("Missing manifest"));
Check(textDiagnostic.Contains("Original fixture")&&textDiagnostic.Contains("Inner fixture")&&textDiagnostic.Contains("metadata unavailable"),"Diagnostic metadata failure preserves original and inner exception");
Check(!DiagnosticText.Describe(new Exception("api_key=fixtureSecret token=fixtureToken"),()=>"Bearer fixtureAuth").Contains("fixtureSecret"),"Diagnostic secrets redacted");
var startup=new StartupGate();var starts=0;
Check(startup.Run(()=>starts++),"First startup executes");Check(!startup.Run(()=>starts++)&&starts==1,"Repeated startup adds no side effects");
var parallelGate=new StartupGate();var parallelCount=0;Parallel.For(0,12,_=>parallelGate.Run(()=>parallelCount++));Check(parallelCount==1,"Concurrent initialization executes once");
var failedGate=new StartupGate();var startupFailure=new InvalidOperationException("Fixture API missing");
try{failedGate.Run(()=>throw startupFailure);}catch(InvalidOperationException e){Check(ReferenceEquals(e,startupFailure),"Startup preserves original failure");}
try{failedGate.Run(()=>starts++);Check(false,"Failed startup cannot retry");}catch(InvalidOperationException e){Check(ReferenceEquals(e.InnerException,startupFailure)&&starts==1,"Failed startup cannot resume partially");}
var recursiveGate=new StartupGate();try{recursiveGate.Run(()=>recursiveGate.Run(()=>{}));Check(false,"Recursive startup rejected");}catch(InvalidOperationException){Check(true,"Recursive initialization fails clearly");}
var resolved=ApiContract.Require(typeof(ApiFixture),"Operation",typeof(Task),[typeof(int)]);
Check(resolved.GetParameters().Single().ParameterType==typeof(int),"Exact signature ignores unrelated overloads");
Check(ApiContract.Require(typeof(ApiFixture),"GenericTask",typeof(Task),Type.EmptyTypes).ReturnType==typeof(Task<int>),"Generic Task return remains compatible");
foreach(var name in new[]{"Missing","WrongReturn"})try{ApiContract.Require(typeof(ApiFixture),name,typeof(Task),Type.EmptyTypes);Check(false,"Drift must fail");}catch(MissingMethodException e){Check(e.Message.Contains(name)&&e.Message.Contains("Expected")&&e.Message.Contains("Available"),"API failure identifies expected and available signatures");}
try{ApiContract.Invoke(typeof(ApiFixture).GetMethod("ThrowOriginal")!,null,[]);Check(false,"Reflection must propagate failure");}catch(InvalidOperationException e){Check(ReferenceEquals(e,ApiFixture.Failure),"Reflection preserves original exception identity");}
PilotRewardChecks.Run(Check);
foreach(var upgraded in new[]{false,true}){
    var slow=new CardDesign("mage_slow_incantation",upgraded);
    Check(slow.Cost==1&&slow.Amount("nextEnergy")==1&&slow.Amount("nextDraw")==1&&slow.Amount("nextBlock")==3,"Slow Incantation stays paid with unchanged delayed payout");
    Check(slow.Block==(upgraded?2:0)&&!slow.Row.Flag("exhaust"),"Slow Incantation upgrades protection without free cycling");
    var quiver=new CardDesign("ranger_second_quiver",upgraded);
    Check(quiver.Row.Flag("exhaust")&&quiver.Cost==0&&quiver.Amount("hpLoss")==0,"Second Quiver keeps free single-use recovery in both forms");
    var fountain = new CardDesign("mage_mana_fountain", upgraded);
    Check(fountain.Cost == 1 && fountain.Amount("energy") == 0 && fountain.Row.Text("power") == "mana_fountain" &&
        fountain.Magic == (upgraded ? 4 : 3) && fountain.Row.Flag("exhaust"),
        "Mana Fountain grants the delayed Energy through a bounded countdown");
    var bookmark=new CardDesign("mage_eternal_bookmark",upgraded);
    Check(bookmark.Cost==(upgraded?1:2)&&bookmark.Magic==1&&bookmark.Row.Text("power")=="retained_draw","Eternal Bookmark returns one chosen card; upgrade reduces setup cost");
    var recovery=new CardDesign("knight_battlefield_recovery",upgraded);
    Check(recovery.Cost==1&&recovery.Amount("draw")==0&&recovery.Amount("heal")==0&&recovery.Row.Text("special")=="exhaust_recover"&&recovery.SpecialAmount==(upgraded?3:2)&&recovery.Row.Flag("exhaust")&&recovery.Rules().Contains("For each, draw 1 card and heal 3 HP."),"Battlefield Recovery draws and heals only for cards it Exhausts");
    // Class-theme pass after 2.0.0: each card now leans on its class mechanic.
    var fireball=new CardDesign("fireball",upgraded);
    Check(fireball.Cost==2&&fireball.Damage==(upgraded?18:14)&&fireball.SpecialAmount==(upgraded?4:3)&&!fireball.Retain&&fireball.Row.Text("special")=="overflow_damage_reset","Fireball grows from wasted Arcane Charges");
    var inferno=new CardDesign("mage_inferno_wave",upgraded);
    Check(inferno.Cost==2&&inferno.Row.Flag("aoe")&&inferno.Damage==(upgraded?14:10)&&inferno.Row.Text("special")=="arcane_aftershock"&&inferno.SpecialAmount==4,"Inferno Wave pays off Overload");
    var bloodMana=new CardDesign("mage_blood_to_mana",upgraded);
    Check(bloodMana.Cost==0&&bloodMana.Amount("hpLoss")==3&&bloodMana.Amount("energy")==(upgraded?2:1)&&bloodMana.Row.Text("special")=="charge_gain"&&bloodMana.SpecialAmount==1&&bloodMana.Row.Flag("exhaust"),"Blood to Mana converts HP into Energy and an Arcane Charge");
    var bastion=new CardDesign("bastion",upgraded);
    Check(bastion.Cost==(upgraded?0:1)&&bastion.Amount("dexterity")==2&&bastion.Row.Text("power")=="counterguard_plus"&&bastion.Magic==1,"Bastion raises the Discipline cap");
    var surge=new CardDesign("surge",upgraded);
    Check(surge.Cost==(upgraded?0:1)&&!surge.Row.Flag("ethereal")&&surge.Amount("strength")==0&&surge.Row.Text("power")=="charge_persist","Spell Surge spares the first paid Attack's Arcane Charge each turn");
    var axe=new CardDesign("knight_executioner_axe",upgraded);
    Check(axe.Cost==2&&axe.Amount("hpLoss")==2&&axe.Row.Text("special")=="blood_double"&&axe.Rules().Contains("Hits twice if you lost HP from a card this turn."),"Executioner Axe costs HP and pays off earlier HP costs");
    var vengeful=new CardDesign("knight_vengeful_armor",upgraded);
    Check(vengeful.Cost==1&&vengeful.Block==3&&vengeful.Row.Text("power")=="block_retaliate"&&vengeful.Magic==(upgraded?5:4),"Vengeful Armor rewards fully Blocked hits");
    var snipe=new CardDesign("snipe",upgraded);
    Check(snipe.Cost==2&&snipe.Damage==(upgraded?13:10)&&!snipe.Retain&&!snipe.Row.Flag("exhaust")&&snipe.Row.Text("special")=="hand_shot"&&snipe.SpecialAmount==(upgraded?6:5)&&snipe.Rules().StartsWith("Discard your hand.")&&snipe.Rules().EndsWith("for each card discarded."),"Snipe discards the hand for damage and stays in the deck");
    var retreat=new CardDesign("retreat",upgraded);
    Check(retreat.Cost==1&&retreat.Block==(upgraded?8:6)&&retreat.Amount("draw")==1&&retreat.Amount("discard")==1,"Retreat draws then discards");
    var avalanche=new CardDesign("knight_iron_avalanche",upgraded);
    Check(avalanche.Cost==2&&avalanche.SpecialAmount==14&&avalanche.Row.Flag("exhaust"),"Iron Avalanche fits one paid guard plus its conditional single-use attack in three Energy");
    var woven=new CardDesign("mage_woven_incantation",upgraded);
    Check(woven.Cost==1&&woven.Magic==(upgraded?9:7)&&woven.Rules().Contains("each turn"),
        "Woven Incantation keeps the turn-local trigger and gains more Block");
    var pocket=new CardDesign("ranger_pocket_arsenal",upgraded);
    Check(pocket.Cost==(upgraded?0:1)&&pocket.Amount("draw")==1&&pocket.Row.Flag("exhaust")&&!pocket.Row.Flag("retain")&&
        pocket.Row.Text("special")=="pocket_stash"&&pocket.SpecialAmount==1&&!pocket.RecoverableFromExhaust,
        "Pocket Arsenal pockets one card until next turn, then returns it free");
    var fletching=new CardDesign("ranger_razor_fletching",upgraded);
    Check(fletching.Cost==1&&fletching.Damage==2&&fletching.Hits==2&&
        fletching.Row.Text("special")=="hit_poison"&&fletching.SpecialAmount==(upgraded?3:2),
        "Razor Fletching trims damage and preserves Poison per hit");
}
foreach(var card in Design.Rows("cards").Where(c=>c.Text("id") is not ("ranger_second_quiver" or "mage_grand_thesis" or "ranger_sort_quiver" or "family_motto" or "mage_time_pocket" or "meditate"))){
    Check(card.Number("upgradeDraw")==-1,"Existing draw upgrades preserve the shared resource increment: "+card.Text("id"));
}
foreach(var upgraded in new[]{false,true}){
    var timePocket=new CardDesign("mage_time_pocket",upgraded);
    Check(timePocket.Magic==1&&timePocket.Amount("draw")==(upgraded?3:2),"Time Pocket retains the hand for 1 turn even upgraded");
}
foreach(var upgraded in new[]{false,true}){
    var spellweave=new CardDesign("mage_spellweave",upgraded);
    Check(spellweave.Cost==1,"Spellweave always pays Energy, including after upgrade");
    Check(spellweave.Amount("nextEnergy")==1&&spellweave.Amount("nextDraw")==1,"Spellweave grants one delayed card and one delayed Energy at either upgrade level");
    Check(spellweave.Block==(upgraded?2:0)&&!spellweave.Row.Flag("exhaust"),"Spellweave upgrades modest immediate protection while remaining reusable");
}
LifecycleChecks.Run(Check,directory);
foreach(var up in new[]{false,true}) {
    var reset=new CardDesign("ranger_trail_reset",up);
    Check(reset.Row.Flag("exhaust")&&reset.Cost==(up?0:1)&&reset.Row.Text("special")=="refill_hand","Trail Reset keeps its hand exchange and cost but cannot replay the free Reflex loop");
}
foreach(var up in new[]{false,true}) {
    foreach(var drawless in new[]{"knight_battle_meditation","knight_reforge","mage_ember_dart","mage_rune_detonation","mage_rewrite","ranger_hidden_knife","ranger_reposition"})
        Check(new CardDesign(drawless,up).Amount("draw")==0&&!new CardDesign(drawless,up).Exhaust,drawless+" no longer draws");
    var knife=new CardDesign("ranger_hidden_knife",up);var dart=new CardDesign("mage_ember_dart",up);
    Check(knife.Damage==(up?4:2)&&knife.SpecialAmount==(up?6:4)&&dart.Damage==(up?2:1)&&dart.SpecialAmount==(up?4:3),"Hidden Knife and Ember Dart leave room for Manor Strength");
    Check(new CardDesign("knight_reforge",up).Block==(up?7:4)&&new CardDesign("ranger_reposition",up).Block==(up?8:5),"Reforge and Reposition Block");
}
foreach(var up in new[]{false,true}) {
    var dose=new CardDesign("ranger_double_dose",up);var reserve=new CardDesign("ranger_venom_reserve",up);
    Check(dose.Cost==1&&!dose.Row.Flag("exhaust")&&!dose.Row.Flag("retain"),"Double Dose is a paid repeatable poison starter");
    Check(dose.Row.Text("special")=="poison_twice"&&dose.SpecialAmount==(up?4:3)&&dose.Hits==2&&dose.Rules()==(up?"Apply 4 Poison twice.":"Apply 3 Poison twice."),"Double Dose always applies two doses; the upgrade makes them stronger");
    Check(reserve.Row.Text("special")=="discard_poison"&&!reserve.Row.Flag("retain")&&!reserve.Row.Flag("exhaust")&&reserve.Cost==1&&reserve.Amount("poison")==(up?6:4)&&reserve.SpecialAmount==(up?6:4),"Venom Reserve poisons when played or discarded");
}
// #236: a copied family is applied from family-import.json with a backup, and never orphans a local run.
{
    var dir=Path.Combine(directory,"transfer");Directory.CreateDirectory(dir);var home=Path.Combine(dir,"family.json");var import=Path.Combine(dir,FamilyTransfer.ImportName);
    var local=FamilyProfile.Load(home);local.crowns=3;local.Save(home);
    var other=new FamilyProfile();other.crowns=40;other.Save(Path.Combine(dir,"other.json"));File.Copy(Path.Combine(dir,"other.json"),import);
    Check(FamilyTransfer.ApplyPending(home)!.StartsWith("Family imported")&&FamilyProfile.Load(home).crowns==40&&!File.Exists(import),"Family import replaces the local family");
    Check(Directory.GetFiles(Path.Combine(dir,"backups")).Any(b=>FamilyProfile.Load(b).crowns==3),"Family import keeps the previous family as a backup");
    Check(FamilyTransfer.ApplyPending(home)==null,"No pending import is a no-op");
    File.WriteAllText(import,"{\"not\":\"a family\"}");Check(FamilyTransfer.ApplyPending(home)!.StartsWith("Family import rejected")&&FamilyProfile.Load(home).crowns==40&&!File.Exists(import),"Invalid imports are set aside");
    foreach(var set in Directory.GetFiles(dir,FamilyTransfer.ImportName+".rejected-*"))File.Delete(set); // Same-second names would collide.
    File.WriteAllText(import,"{\"schema\":2,\"new_family_format\":true}");var newer=FamilyTransfer.ApplyPending(home)!;
    Check(newer.StartsWith("Family import rejected")&&newer.Contains("newer version")&&!newer.Contains("not a valid")&&FamilyProfile.Load(home).crowns==40&&!File.Exists(import),"An import from a newer mod version is named as such");
    var running=FamilyProfile.Load(home);running.selected=new(){classId="knight",traits=[]};running.Begin(5);running.Save(home);File.Copy(Path.Combine(dir,"other.json"),import);
    Check(FamilyTransfer.ApplyPending(home)!.StartsWith("Family import waiting")&&File.Exists(import)&&FamilyProfile.Load(home).active!=null,"An import never orphans a local active run");
}
PersistenceChecks.Run(Check,directory);
Console.WriteLine(JsonSerializer.Serialize(new { result = "passed", assertions = count, cards = Design.Rows("cards").Count, inheritedTraits = traitIds.Length, familyFixture = directory }));

public static class ApiFixture
{
 public static readonly InvalidOperationException Failure=new("Original reflected exception");
 public static Task Operation(int value)=>Task.CompletedTask;
 public static Task Operation(string value)=>Task.CompletedTask;
 public static Task<int> GenericTask()=>Task.FromResult(1);
 public static int WrongReturn()=>0;
 public static void ThrowOriginal()=>throw Failure;
}
