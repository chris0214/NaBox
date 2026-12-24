using System;
using System.Collections.Generic;
using System.Linq;

namespace NaRoom
{
    public partial struct Wall
    {
        public double Station(PlanPoint p)=>a+Length*Project(p);
        public PlanPoint OnWall(double station,double offset=0)
        {
            double t=(station-a)/Length;
            double clipped=Math.Max(0,Math.Min(1,t));
            var axis=Direction(clipped);
            var n=vertical?NormalDir:axis.Left;
            return At(clipped)+n*offset+axis*((t-clipped)*Length);
        }
    }

    public sealed partial class Layout
    {
        void CheckReveal(Wall w,int left,int right,int anchor)
        {
            foreach(int side in new[]{-1,1})
            {
                var low=Seam(w,true,side);var high=Seam(w,false,side);
                if(left<Math.Max(Half,Math.Ceiling(w.Station(low))) ||
                   right>Math.Min(w.b-Half,Math.Floor(w.Station(high))))
                    throw new LayoutError("门窗碰到转角，请缩窄或往墙中间移一点。",anchor);
            }
        }

        // The wall remains one editable edge. Only its generated ribbons are
        // split. Multiple stacked openings can share the same horizontal range.
        IEnumerable<Block> PerforatedWall(Wall wall,Opening[] doors,Cutout[] holes)
        {
            var gaps=doors.Select(d=>(left:d.Left,right:d.Right,bottom:0,top:d.height))
                .Concat(holes.Select(c=>(c.left,c.right,c.bottom,c.top))).OrderBy(g=>g.bottom).ToArray();
            var ends=gaps.SelectMany(g=>new[]{g.left,g.right}).Concat(new[]{0,wall.Length})
                .Distinct().OrderBy(x=>x).ToArray();
            for(int i=1;i<ends.Length;i++)
            {
                int l=ends[i-1],r=ends[i];
                Block Piece(int y0,int y1)
                {
                    var b=Band(wall,l/(double)wall.Length,r/(double)wall.Length,false);
                    b.y0=y0;b.y1=y1;
                    return b;
                }
                int from=0;
                foreach(var gap in gaps)
                {
                    if(gap.left>=r || gap.right<=l)continue;
                    if(gap.bottom>from)yield return Piece(from,gap.bottom);
                    from=Math.Max(from,gap.top);
                }
                if(from<Height)yield return Piece(from,Height);
            }
        }

        // Assign by the old centre on split / merge. A moved or re-bent edge
        // carries its opening at the same relative station, preserving width.
        void TransferPortals(Layout source,List<Wall> hosts)
        {
            (Wall wall,int station) Destination(int id,int pos,int anchor)
            {
                var old=source.GetWall(id);
                var next=hosts.Find(w=>w.id==id);
                double t=(pos-old.a)/(double)old.Length;
                var at=old.At(t);
                if(!next.free && !old.free && old.vertical==next.vertical)
                    at=next.OnWall(pos);
                else
                {
                    bool trimmed=old.Distance(next.P)<1.6 && old.Distance(next.Q)<1.6 &&
                        old.Distance(next.At(.5))<1.6;
                    bool joined=next.Distance(old.P)<1.6 && next.Distance(old.Q)<1.6 &&
                        next.Distance(old.At(.5))<1.6;
                    if(!trimmed && !joined)
                    {
                        if((old.Q-old.P).Dot(next.Q-next.P)<0)t=1-t;
                        at=next.At(t);
                    }
                }
                var match=walls.Where(w=>w.Distance(at)<1.6).OrderBy(w=>w.Distance(at))
                    .ThenByDescending(w=>w.id==id).FirstOrDefault();
                if(match.id==0)throw new LayoutError("墙角碰到门窗，请往回拖一点。",anchor);
                return (match,(int)Math.Round(match.Station(at)));
            }

            openings.Clear();
            foreach(var item in source.openings)
            {
                var d=item;
                var dest=Destination(d.wall,source.GetWall(d.wall).a+d.offset,d.id);
                d.wall=dest.wall.id;d.offset=dest.station-dest.wall.a;
                Insert(d);
            }
            for(int i=0;i<cuts.Count;i++)
            {
                var c=cuts[i];if(!c.wall)continue;
                var dest=Destination(c.host,c.left+c.Width/2,c.id);
                int width=c.Width;
                c.left=dest.station-width/2;c.right=c.left+width;
                c.host=dest.wall.id;c.targets=new[]{c.host};
                c.axis=dest.wall.vertical?0:2;
                cuts[i]=c;
            }
            ValidateCuts();
        }
    }
}
