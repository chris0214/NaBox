using System;
using System.Collections.Generic;
using System.Linq;

namespace NaRoom
{
    public sealed partial class Layout
    {
        bool HasDeck(Room strip)
        {
            // A single slab and adjoining tiles count equally. Every horizontal
            // slice must reach the wall without a break.
            var deck=solids.Where(b=>!b.Shaped && b.y1==0 && b.x0<strip.x1 && b.x1>strip.x0 &&
                b.z0<strip.z1 && b.z1>strip.z0).OrderBy(b=>b.x0).ToList();
            int z=strip.z0;
            while(z<strip.z1)
            {
                int x=strip.x0,back=strip.z1;
                foreach(var b in deck)
                {
                    if(b.z0>z || b.z1<=z || b.x1<=x) continue;
                    if(b.x0>x) return false;
                    back=Math.Min(back,b.z1);
                    x=b.x1;
                    if(x>=strip.x1) break;
                }
                if(x<strip.x1) return false;
                z=back;
            }
            return true;
        }

        IEnumerable<Room> RoofCells(int scope)
        {
            foreach(var r in Floors) if(scope<0 || r.id==scope) yield return r;
            if(scope<0 && Floors.Count!=0)
                foreach(var part in Porches()) yield return part.strip;
        }

        // A supported eaves beam parallel to the outer wall may shelter a porch.
        // Both end posts and an actual deck touching the wall must be present.
        // Free-standing sheds and unrelated whiteboxes never extend a room roof.
        public IEnumerable<(Room strip,Fixture beam)> Porches()
        {
            foreach(var beam in fixtures)
            {
                int top=beam.elevation+beam.height;
                if(beam.kind!=FixtureKind.Beam || top<Height || top>Height+100 ||
                    beam.x!=beam.endX && beam.z!=beam.endZ) continue;
                bool alongX=beam.z==beam.endZ;
                int line=alongX?beam.z:beam.x;
                int a=alongX?Math.Min(beam.x,beam.endX):Math.Min(beam.z,beam.endZ);
                int b=a+beam.Run;
                var posts=fixtures.Where(p=>p.kind==FixtureKind.Column &&
                    p.elevation+p.height>=beam.elevation-20 && p.elevation+p.height<=top+20 &&
                    p.elevation<beam.elevation &&
                    Math.Abs((alongX?p.z:p.x)-line)<=p.width/2 &&
                    (alongX?p.x:p.z)>=a-p.width/2 && (alongX?p.x:p.z)<=b+p.width/2)
                    .Select(p=>alongX?p.x:p.z).ToArray();
                if(posts.Length<2 || posts.Max()-posts.Min()<beam.Run*.55f) continue;
                foreach(var wall in walls)
                {
                    if(wall.free || !wall.Exterior || wall.vertical==alongX || (wall.minus==0?line>=wall.line:line<=wall.line)) continue;
                    int lo=Math.Max(a,wall.a),hi=Math.Min(b,wall.b);
                    if(hi-lo<MinRoom || Math.Abs(line-wall.line)<=Half) continue;
                    int finish=Math.Min(Half+beam.width/2,300);
                    if(lo-wall.a<=finish) lo=wall.a;
                    if(wall.b-hi<=finish) hi=wall.b;
                    var strip=new Room();
                    strip.SetLow(alongX,lo);strip.SetHigh(alongX,hi);
                    strip.SetLow(!alongX,Math.Min(line,wall.line));strip.SetHigh(!alongX,Math.Max(line,wall.line));
                    if(HasDeck(strip)) yield return (strip,beam);
                }
            }
        }

        bool SeatRoof(ref Fixture f)
        {
            var cells=RoofCells(f.roofScope).ToArray();
            if(cells.Length==0) return false;
            int x=cells.Min(r=>r.x0),z=cells.Min(r=>r.z0),a=cells.Max(r=>r.x1),b=cells.Max(r=>r.z1);
            if(a-x<500 || b-z<500) return false;
            f.x=x;f.z=z;f.endX=a;f.endZ=b;f.elevation=Height+100;
            return true;
        }
        void FollowRoofs()
        {
            for(int i=0;i<fixtures.Count;i++)
            {
                var f=fixtures[i];
                if(f.kind!=FixtureKind.Roof || f.roofScope==0) continue;
                // Opening the enclosure temporarily must never delete a hand-finished roof.
                if(!SeatRoof(ref f) && f.roofScope>0 && !openRooms.Any(r=>r.id==f.roofScope)) f.roofScope=0;
                fixtures[i]=f;
            }
        }

        // Sweep the union in both directions. Merge equal consecutive spans, even
        // across room partitions, so a room divider never creates an extra ridge.
        public List<Room> RoofBays(Fixture f)
        {
            if(UsesRoofContour(f))return Floors.Where(r=>f.roofScope<0 || r.id==f.roofScope).ToList();
            if(f.roofScope==0 || !RoofCells(f.roofScope).Any()) return new List<Room>{new Room{x0=Math.Min(f.x,f.endX),z0=Math.Min(f.z,f.endZ),
                x1=Math.Max(f.x,f.endX),z1=Math.Max(f.z,f.endZ)}};
            var cells=RoofCells(f.roofScope).ToArray();
            List<Room> Sweep(bool acrossX)
            {
                var result=new List<Room>();
                var active=new Dictionary<(int,int),int>();
                var lines=cells.SelectMany(r=>new[]{r.Low(!acrossX),r.High(!acrossX)}).Distinct().OrderBy(k=>k).ToArray();
                for(int k=1;k<lines.Length;k++)
                {
                    int lo=lines[k-1],hi=lines[k];
                    var parts=cells.Where(r=>r.Low(!acrossX)<=lo && r.High(!acrossX)>=hi)
                        .OrderBy(r=>r.Low(acrossX)).ToArray();
                    for(int i=0;i<parts.Length;i++)
                    {
                        int start=parts[i].Low(acrossX),end=parts[i].High(acrossX);
                        while(i+1<parts.Length && parts[i+1].Low(acrossX)<=end)
                            end=Math.Max(end,parts[++i].High(acrossX));
                        if(active.TryGetValue((start,end),out int index) && result[index].High(!acrossX)==lo)
                        {
                            var r=result[index];r.SetHigh(!acrossX,hi);result[index]=r;
                        }
                        else
                        {
                            var r=new Room();r.SetLow(acrossX,start);r.SetHigh(acrossX,end);
                            r.SetLow(!acrossX,lo);r.SetHigh(!acrossX,hi);
                            active[(start,end)]=result.Count;result.Add(r);
                        }
                    }
                }
                return result;
            }
            var primary=Sweep(!f.RidgeAlongZ);var alternate=Sweep(f.RidgeAlongZ);
            return alternate.Count<primary.Count?alternate:primary;
        }
    }
}
