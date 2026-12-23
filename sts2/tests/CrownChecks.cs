using SpireLegacy;
public static class CrownChecks
{
    public static void Run(Action<bool,string> check)
    {
        check(CrownEarnings.Qualify(0,false,false,0,0,0,0,99)==(0,0),"Starting gold cannot pay crowns");
        check(CrownEarnings.Qualify(1,false,false,100,0,0,0,199)==(0,0),"Neow/free events without combat cannot pay crowns");
        check(CrownEarnings.Qualify(0,false,true,0,0,0,0,99)==(1,0),"Real first-fight death retains participation credit");
        check(CrownEarnings.Qualify(3,true,false,75,0,0,0,174)==(3,75),"Earned gold excludes starting capital");
        check(CrownEarnings.Qualify(3,true,false,75,50,0,0,124)==(3,25),"Earned gold is spent first");
        check(CrownEarnings.Qualify(3,true,false,75,100,0,0,74)==(3,0),"Spending beyond gains cannot convert starting gold");
        check(CrownEarnings.Qualify(3,true,false,75,0,5,20,149)==(3,50),"Lost/stolen gold cannot convert");
        check(CrownEarnings.Qualify(3,true,false,75,0,0,0,10)==(3,10),"Conversion cannot exceed actual gold");
        for(var remaining=0;remaining<200;remaining++)for(var gain=0;gain<200;gain++) {
            var a=CrownEarnings.Qualify(2,true,false,gain,40,5,10,remaining);
            check(a.floors==2&&a.gold==Math.Min(remaining,Math.Max(0,gain-55)),"Earned-gold conservation grid");
        }
        var family=new FamilyProfile{crowns=1,selected=new(){classId="knight",traits=[]}};var run=family.Begin(1);
        check(family.Settle(run.id,1,0,false,6)==2&&family.chronicle.classes["knight"].maxFloor==6,"Chronicle uses reached floor separately from paid progress");
        // First payout: at least the first Living Quarters and Blacksmith levels, once per family.
        var first=Design.Get("systems","first_payout").Number("amount");
        foreach(var next in new[]{"smith","armory"})
            check(Design.Get("manor","vitality").Number("firstCost")+Design.Get("manor",next).Number("firstCost")==first,"First payout exactly covers Living Quarters and "+next);
        FamilyProfile Paid(int crowns,string? owned,int floors,int gold,bool victory,out int earned,params string[] traits){
            var p=new FamilyProfile{crowns=crowns,selected=new(){classId="knight",traits=[..traits]}};if(owned!=null)p.manor[owned]=1;
            var r=p.Begin(1);check(!r.quick,"No climb skips Neow");earned=p.Settle(r.id,floors,gold,victory);return p;
        }
        var fresh=Paid(0,null,1,0,false,out var paid);
        check(paid==first&&fresh.crowns==first&&fresh.lastEarned==first,"First qualifying loss pays the minimum");
        check(fresh.PreviewPurchases(["vitality","smith"])?.Level("smith")==1,"First payout buys Strength");
        var empty=Paid(0,null,0,0,false,out paid);check(paid==0&&empty.crowns==0&&empty.generation==1,"An untouched climb pays nothing");
        empty.selected=new(){classId="mage",traits=[]};var retry=empty.Begin(2);
        check(empty.Settle(retry.id,3,0,false)==first,"An unpaid climb does not use up the first payout");
        empty.selected=new(){classId="mage",traits=[]};var second=empty.Begin(3);
        check(empty.Settle(second.id,3,0,false)==6&&empty.crowns==first+6,"The second payout is ordinary");
        var spent=Paid(0,"vitality",3,0,false,out paid);check(paid==6&&spent.crowns==6,"Spending the bank to zero does not repeat the first payout");
        Paid(5,null,3,0,false,out paid);check(paid==6,"A family with crowns has already been paid");
        Paid(0,null,50,200,true,out paid);check(paid==153,"A larger first payout is unchanged");
    }
}
