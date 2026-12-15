using HarmonyLib;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Nodes.Screens.RunHistoryScreen;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves.Runs;

namespace SpireLegacy;

// Run History parity for a saved Heir run (#238, #241); entered only via HEIR_TEST_MODE.
public static class RunHistoryParityOracle
{
    public static object Check()
    {
        var entryType=typeof(NMapPointHistoryEntry);
        var small=AccessTools.Method(entryType,"GetSmallHitSfx")!;var big=AccessTools.Method(entryType,"GetBigHitSfx")!;
        var playerField=AccessTools.Field(entryType,"_player")!;
        var heir=ModelDb.Character<HeirCharacter>();var generic=heir.Title.GetFormattedText();
        var entry=new NMapPointHistoryEntry();
        try{
            RunHistoryPlayer Saved(string? cls)=>new(){Id=1,Character=heir.Id,Deck=cls==null?new List<SerializableCard>():[new SerializableCard{Id=NativeCards.Get(cls+"_strike").Id}]};
            object Sounds(CharacterModel character,string? cls){
                playerField.SetValue(entry,Saved(cls));
                return new{small=(List<string>)small.Invoke(entry,[character])!,big=(List<string>)big.Invoke(entry,[character])!};
            }
            var classes=new[]{"knight","mage","ranger"};
            var sounds=classes.ToDictionary(c=>c,c=>Sounds(heir,c));
            var tips=classes.ToDictionary(c=>c,c=>{
                var hover=new LocString("run_history","PLAYER_HOVER");hover.Add("PlayerName",generic);hover.Add("CharacterName",string.Empty);
                var tip=HeirRunHistoryIcon.Rename(new HoverTip(hover),generic,HeirRunHistoryIcon.ClassName(c));
                return new{title=tip.Title,description=tip.Description,named=HeirRunHistoryIcon.ClassName(c)};
            });
            var patched=new[]{AccessTools.Method(typeof(NRunHistory),"SelectPlayer"),AccessTools.Method(typeof(NDeckHistoryEntry),"Reload"),small,big}
                .ToDictionary(m=>m!.DeclaringType!.Name+"."+m.Name,m=>Harmony.GetPatchInfo(m)?.Owners.Contains(NativeStartup.Owner)==true);
            return new{
                generic,sounds,unknown=Sounds(heir,null),ironclad=Sounds(ModelDb.Character<Ironclad>(),null),tips,patched,
                inferred=classes.ToDictionary(c=>c,c=>HeirRunHistoryIcon.ClassOf(Saved(c))),
                tints=classes.Append("unknown").ToDictionary(c=>c,c=>HeirRunHistoryDeckColor.Tint(c=="unknown"?null:c).ToHtml(false)),
            };
        }finally{entry.Free();}
    }
}
