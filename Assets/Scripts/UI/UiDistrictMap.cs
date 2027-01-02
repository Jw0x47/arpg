using System.Collections.Generic;
using Ashenfall.Core;
using UnityEngine;

namespace Ashenfall.UI
{
    public sealed partial class AshenfallUI
    {
        // A route follows actual reciprocal connectors. A straight arrow at Market
        // Square would send players over a parapet in the southern districts.
        sealed class RouteChart
        {
            public readonly DungeonLayoutData Layout;
            public readonly int Home;
            public readonly int[] Next;
            public readonly Vector3[] Mouth;
            public readonly Vector2[] Positions;
            public readonly float Width,Height;
            public readonly bool[] OnRoute,Beacons,Keepers;
            public int Here {get;private set;}=-1;
            public int Hops {get;private set;}

            public RouteChart(DungeonLayoutData layout,Vector3 bank)
            {
                Layout=layout;
                int n=layout.Rooms.Count;
                Mouth=new Vector3[n]; Next=new int[n];
                Positions=new Vector2[n]; OnRoute=new bool[n];
                Beacons=new bool[n]; Keepers=new bool[n];
                System.Array.Fill(Next,-1);
                Home=Nearest(bank);
                Next[Home]=Home;
                Mouth[Home]=bank;
                var queue=new Queue<int>();
                queue.Enqueue(Home);
                while(queue.Count>0)
                {
                    int from=queue.Dequeue();
                    foreach(var link in layout.Connections)
                    {
                        int to=link.From==from?link.To:link.To==from?link.From:-1;
                        if(to<0 || Next[to]>=0)continue;
                        Next[to]=from;
                        Mouth[to]=link.From==to?link.Start:link.End;
                        queue.Enqueue(to);
                    }
                }
                // Compress physical gaps to show the entire district graph with
                // equally legible labels, regardless of individual room dimensions.
                var cols=new List<float>(); var rows=new List<float>();
                foreach(var r in layout.Rooms)
                {
                    if(!cols.Contains(r.Center.x))cols.Add(r.Center.x);
                    if(!rows.Contains(r.Center.z))rows.Add(r.Center.z);
                }
                cols.Sort(); rows.Sort(); rows.Reverse();
                float dx=815f/cols.Count,dy=526f/rows.Count;
                Width=Mathf.Min(152,dx-18); Height=Mathf.Min(59,dy-15);
                for(int i=0;i<n;i++)
                {
                    Vector3 center=layout.Rooms[i].Center;
                    Positions[i]=new Vector2(57+dx*(cols.IndexOf(center.x)+.5f),
                        100+dy*(rows.IndexOf(center.z)+.5f));
                }
            }

            int Nearest(Vector3 position)
            {
                float distance=float.PositiveInfinity;
                int nearest=0;
                for(int i=0;i<Layout.Rooms.Count;i++){
                    var r=Layout.Rooms[i];
                    Vector3 v=position-r.Center;
                    float dx=Mathf.Max(0,Mathf.Abs(v.x)-r.Size.x*.5f);
                    float dz=Mathf.Max(0,Mathf.Abs(v.z)-r.Size.z*.5f);
                    float sq=dx*dx+dz*dz;
                    if(sq<distance){distance=sq;nearest=i;}
                }
                return nearest;
            }

            public void Landmarks(List<UiMarker> markers)
            {
                System.Array.Clear(Beacons,0,Beacons.Length);
                System.Array.Clear(Keepers,0,Keepers.Length);
                foreach(var m in markers)
                {
                    if(m.Symbol==MapSymbol.Waypoint)Beacons[Nearest(m.Position)]=true;
                    if(m.Symbol==MapSymbol.Boss)Keepers[Nearest(m.Position)]=true;
                }
            }

            public void Locate(Vector3 player)
            {
                int tile=Nearest(player);
                if(Here==tile)return;
                Here=tile;
                System.Array.Clear(OnRoute,0,OnRoute.Length);
                Hops=0;
                for(int i=tile;i>=0&&!OnRoute[i];i=Next[i])
                {
                    OnRoute[i]=true;
                    if(i!=Home)Hops++;
                }
            }
        }

        RouteChart chart;
        void LocatePlayer()
        {
            if(!ReferenceEquals(chart?.Layout,d.Layout))
                chart=new RouteChart(d.Layout,d.ReturnPoint);
            chart.Locate(d.Camera.transform.position);
        }

        string Place(int i)=>d.DistrictNames!=null&&(uint)i<d.DistrictNames.Length
            ? d.DistrictNames[i]:d.AreaName??"District";
        string City(int i)=>d.DistrictFactions!=null&&(uint)i<d.DistrictFactions.Length
            ? d.DistrictFactions[i]??"harvest":"harvest";
        static Color Banner(string faction)=>faction switch
        {
            "forge"=>Ember, "vanguard"=>Hex(0x9ccaff), "arcana"=>Hex(0xdcb0ff),
            "divine"=>Hex(0xffced0), "merchant"=>Gold, _=>Hex(0x9bd79c)
        };
        static string Specialty(string faction)=>faction switch
        {
            "forge"=>"Materials", "vanguard"=>"Gear", "arcana"=>"Knowledge",
            "divine"=>"Relics", "merchant"=>"Gold", _=>"Supplies"
        };
        string BankDirection()
        {
            int i=chart.Here;
            if(i==chart.Home)return $"{Key(BindAction.Interact)}   /   Bank at the gold arch";
            int to=chart.Next[i];
            if(to<0)return "Return to Market Square";
            Vector3 v=d.Layout.Rooms[to].Center-d.Layout.Rooms[i].Center;
            string way=Mathf.Abs(v.x)>Mathf.Abs(v.z)?(v.x>0?"East":"West"):(v.z>0?"North":"South");
            return way+" to "+Place(to);
        }

        void DistrictMap()
        {
            Fill(-2000,-2000,5280,4720,A(Ink,.65f));
            Card(31,28,1218,664);
            Label(62,45,235,40,"The Six Cities",28,White,Left,true);
            Label(326,49,235,34,$"Life   {d.Hero.Life:0} / {d.Stats.MaxLife:0}",16,LowLife?Red:Grey,Left,true);
            Label(572,49,279,34,$"North up     /     {Key(BindAction.Map)} to close",16,Grey,Right);
            chart.Landmarks(d.Markers);
            Fill(60,90,795,1,Border);
            Fill(884,49,1,621,Border);
            foreach(var link in d.Layout.Connections)
            {
                int i=link.From,j=link.To;
                bool home=chart.OnRoute[i]&&chart.OnRoute[j]&&(chart.Next[i]==j||chart.Next[j]==i);
                var a=chart.Positions[i];var b=chart.Positions[j];
                Line(a.x,a.y,b.x,b.y,home?Gold:Tint(Grey,.58f),home?4:2);
            }
            for(int i=0;i<chart.Positions.Length;i++)
            {
                var pos=chart.Positions[i];
                float w=chart.Width,h=chart.Height,x=pos.x-w/2,y=pos.y-h/2;
                bool here=i==chart.Here,home=i==chart.Home;
                string city=City(i);
                Color banner=Banner(city);
                Color edge=here?Teal:chart.OnRoute[i]?Gold:Tint(banner,.68f);
                if(here)Frame(x-3,y-3,w+6,h+6,Ink,Teal);
                Frame(x,y,w,h,Tint(here?Teal:banner,here?.33f:.15f),edge);
                if(home)Icon(ArchGlyph,x+6,y+3,20,Gold);
                if(chart.Keepers[i])Icon(UiArt.Skills[14],x+5,y+2,20,Red);
                if(chart.Beacons[i])Icon(UiArt.Star,x+w-26,y+2,20,Teal);
                Label(x+8,y+2,w-16,21,here?"YOU":city.ToUpperInvariant(),13,here?Teal:banner,Center,true);
                Label(x+5,y+22,w-10,h-25,Place(i),15,White,Center,false,true);
            }
            Diamond(71,652,5,Teal);
            Label(87,635,57,34,"You",16,Teal,Left);
            Icon(ArchGlyph,146,638,26,Gold);
            Label(180,635,128,34,"Return route",16,Gold,Left);
            Icon(UiArt.Star,308,640,23,Teal);
            Label(337,635,89,34,"Beacon",16,Teal,Left);
            Icon(UiArt.Skills[14],423,640,23,Red);
            Label(455,635,81,34,"Keeper",16,Red,Left);
            Label(541,635,315,34,$"Seed  {d.Layout.Seed}    /    {BuildId}",15,Grey,Right);
            int at=chart.Here;
            bool relaxed=d.Options.RelaxedVaultTimer;
            Color timer=!relaxed&&d.Away&&d.DistrictSeconds<=120?Red:Gold;
            Label(911,51,304,29,d.Away?(relaxed?"RELAXED  TIMER":"RETURN  BEFORE  ZERO"):"AT  MARKET",14,timer,Left,true);
            Label(909,78,303,54,relaxed?"RELAXED":d.Away?Clock(d.DistrictSeconds):"20:00",39,White,Left,true);
            Label(912,132,306,50,d.Away?BankDirection():"Leave Market Square to start the clock.",17,Teal,TextAnchor.UpperLeft,false,true);
            Section(911,194,304,$"CONTRACT     /     {Key(BindAction.Journal)}   JOURNAL");
            Label(911,233,302,30,d.Contract,20,White,Left,true);
            Label(911,274,305,57,d.Objective,16,Grey,TextAnchor.UpperLeft,false,true);
            Section(911,335,304,"CITY  SPECIALTIES");
            int row=0;
            foreach(string id in DistrictKey)
            {
                int y=378+row++*32;
                if(id==City(at))Fill(904,y,317,30,Tint(Banner(id),.18f));
                Diamond(921,y+15,4,Banner(id));
                Label(937,y,129,30,id.ToUpperInvariant(),14,Banner(id),Left,true);
                Label(1066,y,145,30,Specialty(id),16,White,Right);
            }
            Label(911,596,307,72,$"The map stays live. Press Esc to pause or {Key(BindAction.Interact)} at the gold arch to bank your finds.",16,Grey,TextAnchor.UpperLeft,false,true);
        }
        static readonly string[] DistrictKey={"harvest","forge","vanguard","merchant","arcana","divine"};

        public string CurrentTelemetry()
        {
            if (d?.Layout == null) return "";
            if (d.Camera && d.Layout.Rooms.Count > 0) LocatePlayer();
            int i = chart?.Here >= 0 ? chart.Here : 0;
            string district = chart?.Layout == d.Layout && chart != null ? City(i).ToUpperInvariant() + " / " + Place(i) : (d.AreaName ?? "District");
            float feetY = d.Camera ? d.Camera.transform.position.y - 1.62f : 0f;
            string timerText = d.Options.RelaxedVaultTimer ? Clock(d.DistrictSeconds) + " (Relaxed)" : Clock(d.DistrictSeconds);
            return BuildStamp.FormatTelemetry(Application.platform, d.Layout.Seed, district, feetY, d.Contract, timerText, d.RunFinds, d.RunKills);
        }

        void CopyTelemetry()
        {
            if (d?.Layout == null) return;
            GUIUtility.systemCopyBuffer = CurrentTelemetry();
            Notify("Copied playtest telemetry");
        }

        void DistrictHud()
        {
            int i=chart.Here;
            bool relaxed=d.Options.RelaxedVaultTimer;
            bool hurry=!relaxed&&d.Away&&d.DistrictSeconds<=120;
            Color timer=hurry?Red:d.Away?Gold:Teal;
            float feetY=d.Camera?d.Camera.transform.position.y-1.62f:0f;
            string timerText=relaxed?"RELAXED":Clock(d.DistrictSeconds);
            Fill(332,4,660,22,A(Ink,.84f));
            Fill(332,25,660,1,A(Gold,.42f));
            Label(338,4,648,22,BuildStamp.FormatHudOverlay(d.Layout.Seed,Place(i),feetY,d.Contract,timerText,d.RunFinds,d.RunKills),12,Grey,Center,false);
            Fill(21,22,302,133,A(Ink,.89f));
            Fill(21,22,3,133,timer);
            Label(37,27,192,22,City(i).ToUpperInvariant(),13,Banner(City(i)),Left,true);
            Label(37,50,195,27,Place(i),19,White,Left,true);
            Label(232,32,78,34,d.Away?(relaxed?"RELAXED":Clock(d.DistrictSeconds)):"SAFE",22,timer,Right,true);
            Fill(37,83,271,1,Tint(Grey,.45f));
            if(d.Away)Fill(37,82,271*(relaxed?1f:Mathf.Clamp01(d.DistrictSeconds/1200)),3,timer);
            Label(37,90,272,24,$"{Key(BindAction.Journal)}    /    "+(d.Away?d.Contract:"Contract   •   "+d.Contract),15,Gold,Left,true);
            Label(37,114,272,40,d.Away?d.Objective:relaxed?"Leave Market Square to begin. Relaxed timer enabled.":"Leave Market Square to begin. Return within 20 minutes.",15,White,TextAnchor.UpperLeft,false,true);
            if(!string.IsNullOrEmpty(d.Status)&&!d.Status.StartsWith("G   "))
            {
                Fill(21,160,302,29,A(Ink,.79f));
                Label(37,160,272,29,d.Status,15,Teal,Left,true);
            }
            if(d.Away)
            {
                Fill(1006,233,252,62,A(Ink,.88f));
                Icon(ArchGlyph,1017,246,33,Gold);
                Label(1060,238,189,24,hurry?"RETURN NOW":"RETURN ROUTE",14,timer,Left,true);
                Label(1060,260,189,29,BankDirection(),15,White,Left);
            }
            else
            {
                Fill(1057,233,201,59,A(Ink,.90f));
                bool first=d.Hero.DistrictRoll==0;
                Label(1067,236,181,24,first?"FIRST STEPS":"IN THE MARKET",14,Gold,Left,true);
                Label(1067,259,181,27,first?$"WASD  Move     {Key(BindAction.Interact)}  Gather":$"{Key(BindAction.Interact)}   Use arch or storage",15,White,Left);
            }
        }
    }
}
