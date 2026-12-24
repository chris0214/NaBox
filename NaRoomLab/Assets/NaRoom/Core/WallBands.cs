using System;
using System.Collections.Generic;
using System.Linq;

namespace NaRoom
{
    public sealed partial class Layout
    {
        // Intersect the offset tangents of neighbouring edges. Adjacent walls
        // therefore share the same seam, including at a curved T-junction.
        public PlanPoint Seam(Wall w,bool start,int side,double offset=Half)
        {
            int key=start?w.start:w.end;
            var point=start?w.P:w.Q;var dir=w.Away(key);
            int local=start?side:-side;
            var n=dir.Left*local;
            double best=Math.PI*2;
            foreach(var adjacent in walls)
            {
                if(adjacent.id==w.id || adjacent.start!=key && adjacent.end!=key)continue;
                var other=adjacent.Away(key);
                double angle=Math.Atan2(n.Dot(other),dir.Dot(other));
                if(angle<=0)angle+=2*Math.PI;
                best=Math.Min(best,angle);
            }
            double reach=best==Math.PI*2?-offset:offset/Math.Tan(best*.5);
            return point+n*offset+dir*reach;
        }

        Block Band(Wall w,double first,double last,bool fascia)
        {
            int steps=Math.Max(1,(int)Math.Ceiling(w.Steps*(last-first)-1e-7));
            var strip=new List<PlanPoint>(2*steps+4);
            int outside=w.vertical==(w.minus==0)?1:-1;
            void Add(int index,int side)
            {
                double t=index==steps?last:first+(last-first)*index/steps;
                var p=w.At(t);
                if(!fascia || side==outside)
                    p=t==0?Seam(w,true,side):t==1?Seam(w,false,side):p+w.Direction(t).Left*(side*Half);
                strip.Add(p.Grid);
            }
            bool Branch(int key)=>walls.Count(a=>a.start==key || a.end==key)>2;
            for(int i=0;i<=steps;i++)Add(i,-1);
            if(last==1 && !fascia && Branch(w.end))strip.Add(w.Q);
            for(int i=steps;i>=0;i--)Add(i,1);
            if(first==0 && !fascia && Branch(w.start))strip.Add(w.P);
            var block=new Block(Part.Wall,w.id,strip.Min(a=>a.X),fascia?Height:0,strip.Min(a=>a.Z),
                strip.Max(a=>a.X),fascia?(hasUpper?StoreyRise:Height+100):Height,strip.Max(a=>a.Z));
            block.form=Form.Polygon;
            block.path=strip.SelectMany(a=>new[]{a.X,a.Z}).ToArray();
            return block;
        }

        internal IEnumerable<Block> WallBands()
        {
            foreach(var w in walls)
            {
                // Retain rectangular hosts for the established boolean cutter.
                var doors=openings.Where(d=>d.wall==w.id).OrderBy(d=>d.offset).ToArray();
                var holes=cuts.Where(c=>c.wall && c.host==w.id).ToArray();
                if(w.free && (doors.Length>0 || holes.Length>0))
                {
                    foreach(var piece in PerforatedWall(w,doors,holes))yield return piece;
                }
                else if(doors.Length==0 && holes.Length==0)yield return Band(w,0,1,false);
                else
                {
                    int lo=w.a+Half,hi=w.b-Half;
                    foreach(int side in new[]{-1,1})
                    {
                        int Station(bool start)
                        {
                            var v=Seam(w,start,side);
                            return w.vertical?v.Z:v.X;
                        }
                        lo=Math.Max(lo,Station(true));hi=Math.Min(hi,Station(false));
                    }
                    if(doors.Any(d=>w.a+d.Left<lo || w.a+d.Right>hi) || holes.Any(c=>c.left<lo || c.right>hi))
                        throw new LayoutError("斜角碰到门窗了，请把门窗向墙中间移一点。");
                    yield return Band(w,0,(lo-w.a)/(double)w.Length,false);
                    yield return Band(w,(hi-w.a)/(double)w.Length,1,false);
                    Block Span(int a,int b,int y)
                    {
                        var kind=y==0?Part.Wall:Part.Lintel;
                        return w.vertical?new Block(kind,w.id,w.line-Half,y,a,w.line+Half,Height,b):
                            new Block(kind,w.id,a,y,w.line-Half,b,Height,w.line+Half);
                    }
                    int cursor=lo;
                    foreach(var d in doors)
                    {
                        if(w.a+d.Left>cursor)yield return Span(cursor,w.a+d.Left,0);
                        if(d.height<Height)yield return Span(w.a+d.Left,w.a+d.Right,d.height);
                        cursor=w.a+d.Right;
                    }
                    if(hi>cursor)yield return Span(cursor,hi,0);
                }
                if(w.Exterior)yield return Band(w,0,1,true);
            }
        }
    }
}
