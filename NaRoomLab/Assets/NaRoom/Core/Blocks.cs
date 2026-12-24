using System;
using System.Collections.Generic;
using System.Linq;

namespace NaRoom
{
    public enum Part { Floor, Ceiling, Wall, Joint, Lintel, Solid, Infill }

    // A single solid description drives both renderer and collider.
    [Serializable]
    public struct Block
    {
        public Part kind;
        public int source, x0,y0,z0,x1,y1,z1;
        public bool painted;
        public Form form;
        public int yaw,bevel;
        public int[] path;
        public bool Shaped=>form!=Form.Box || yaw!=0;
        public Block(Part kind, int source, int x0,int y0,int z0,int x1,int y1,int z1)
        {
            form=Form.Box;yaw=bevel=0;path=null;
            this.kind=kind; this.source=source; painted=false;
            this.x0=x0; this.y0=y0; this.z0=z0; this.x1=x1; this.y1=y1; this.z1=z1;
            if (x0 >= x1 || y0 >= y1 || z0 >= z1) throw new LayoutError("墙体尺寸无效。");
        }

        public int Min(int axis) => axis==0?x0:axis==1?y0:z0;
        public int Max(int axis) => axis==0?x1:axis==1?y1:z1;
        public void Set(int axis,bool positive,int value)
        {
            if (axis==0) { if(positive) x1=value; else x0=value; }
            if (axis==1) { if(positive) y1=value; else y0=value; }
            if (axis==2) { if(positive) z1=value; else z0=value; }
        }

        // Carve only the generated pieces. The authored host stays intact, including
        // its source ID for picking, transforming, undo and scene round-trips.
        public static IEnumerable<Block> Build(Layout p)
        {
            if(p.cuts==null || p.cuts.Count==0) return Uncut(p);
            return Subtracted(p);
        }

        static IEnumerable<Block> Subtracted(Layout p)
        {
            var tools=new Dictionary<int,List<Block>>();
            foreach(var c in p.cuts)
            foreach(int id in c.targets)
            {
                var b=c.wall?p.Host(c):p.Solid(id);
                if(!tools.TryGetValue(id,out var list)) tools[id]=list=new List<Block>();
                list.Add(c.Volume(b));
            }
            foreach(var b in Uncut(p))
            {
                if(b.kind==Part.Wall && b.Shaped || !tools.TryGetValue(b.source,out var list)) { yield return b; continue; }
                var pieces=new List<Block>{b};
                foreach(var tool in list)
                {
                    var next=new List<Block>();
                    foreach(var part in pieces) Subtract(part,tool,next);
                    pieces=next;
                }
                foreach(var piece in pieces) yield return piece;
            }
            foreach(var c in p.cuts)
            {
                if(c.shape==Aperture.Rectangle) continue;
                var patch=c.Volume(p.Host(c));patch.source=c.id;patch.kind=Part.Infill;
                yield return patch;
            }
        }

        // Peel the six non-overlapping slabs outside the intersection.
        static void Subtract(Block b,Block tool,List<Block> keep)
        {
            for(int i=0;i<3;i++)
                if(b.Max(i)<=tool.Min(i) || b.Min(i)>=tool.Max(i)) {keep.Add(b); return;}
            for(int i=0;i<3;i++)
            {
                if(b.Min(i)<tool.Min(i))
                {
                    var left=b;
                    left.Set(i,true,tool.Min(i));
                    keep.Add(left);
                    b.Set(i,false,tool.Min(i));
                }
                if(b.Max(i)>tool.Max(i))
                {
                    var right=b;
                    right.Set(i,false,tool.Max(i));
                    keep.Add(right);
                    b.Set(i,true,tool.Max(i));
                }
            }
        }

        // Only the cutter must be convex. A curved or recessed room always
        // goes on the subject side, even for stair clearance checks.
        static void ClipSlab(Block b,Room hole,List<Block> keep)
        {
            if(b.x1<=hole.x0 || b.x0>=hole.x1 || b.z1<=hole.z0 || b.z0>=hole.z1)
            {keep.Add(b);return;}
            if(!b.Shaped && !hole.Profiled)
            {
                Subtract(b,new Block(b.kind,b.source,hole.x0,b.y0,hole.z0,hole.x1,b.y1,hole.z1),keep);
                return;
            }
            ClipProfile(b,hole,keep);
        }

        // Measure the actual intersection before rounding vertices to millimetres.
        // Floor tiles do not overlap, so their covered areas can be summed.
        internal static double Coverage(Room shape,Room cutter)
        {
            int dx=Math.Min(shape.x1,cutter.x1)-Math.Max(shape.x0,cutter.x0);
            int dz=Math.Min(shape.z1,cutter.z1)-Math.Max(shape.z0,cutter.z0);
            if(dx<=0 || dz<=0)return 0;
            if(!shape.Profiled && !cutter.Profiled)return (double)dx*dz;
            var b=new Block(Part.Floor,shape.id,shape.x0,-100,shape.z0,shape.x1,0,shape.z1);
            if(shape.Profiled){b.form=Form.Polygon;b.path=shape.contour;}
            var loop=ClipProfile(b,cutter,null);
            if(loop==null)return 0;
            var origin=loop[0];
            double twice=0;
            for(int i=2;i<loop.Count;i++)
            {
                var a=loop[i-1];var c=loop[i];
                twice+=(a.x-origin.x)*(c.z-origin.z)-(a.z-origin.z)*(c.x-origin.x);
            }
            return Math.Abs(twice)*.5;
        }

        static List<(double x,double z)> ClipProfile(Block b,Room hole,List<Block> keep)
        {
            int[] edge=hole.Profiled?hole.contour:
                new[]{hole.x0,hole.z0,hole.x1,hole.z0,hole.x1,hole.z1,hole.x0,hole.z1};
            var loop=new List<(double x,double z)>();
            if(b.Shaped)
                for(int j=0;j<b.path.Length;j+=2)loop.Add((b.path[j],b.path[j+1]));
            else
            {
                loop.Add((b.x0,b.z0));loop.Add((b.x1,b.z0));loop.Add((b.x1,b.z1));loop.Add((b.x0,b.z1));
            }
            int first=keep?.Count??0;
            for(int i=0;i<edge.Length;i+=2)
            {
                int j=(i+2)%edge.Length;
                double dx=edge[j]-edge[i],dz=edge[j+1]-edge[i+1];
                double Side((double x,double z) p)=>dx*(p.z-edge[i+1])-dz*(p.x-edge[i]);
                var inside=new List<(double x,double z)>();
                var outside=keep==null?null:new List<(double x,double z)>();
                var a=loop[loop.Count-1];
                double sa=Side(a);
                foreach(var p in loop)
                {
                    double sp=Side(p);
                    if(sa*sp<0)
                    {
                        double t=sa/(sa-sp);
                        var cut=(a.x+t*(p.x-a.x),a.z+t*(p.z-a.z));
                        inside.Add(cut);outside?.Add(cut);
                    }
                    if(sp>=0)inside.Add(p);
                    if(sp<=0)outside?.Add(p);
                    a=p;sa=sp;
                }
                if(inside.Count<3)
                {
                    if(keep!=null){keep.RemoveRange(first,keep.Count-first);keep.Add(b);}
                    return null;
                }
                if(outside!=null && outside.Count>=3)KeepSlab(b,outside,keep);
                loop=inside;
            }
            return loop;
        }

        static void KeepSlab(Block b,List<(double x,double z)> points,List<Block> keep)
        {
            var loop=points.Select(p=>(x:(int)Math.Round(p.x),z:(int)Math.Round(p.z))).Distinct().ToArray();
            if(loop.Length<3)return;
            b.x0=loop.Min(p=>p.x);b.x1=loop.Max(p=>p.x);
            b.z0=loop.Min(p=>p.z);b.z1=loop.Max(p=>p.z);
            long twice=0;
            for(int i=0;i<loop.Length;i++)
            {
                var a=loop[i];var c=loop[(i+1)%loop.Length];
                twice+=(long)a.x*c.z-(long)a.z*c.x;
            }
            if(twice<=0)return;
            bool box=twice==2L*(b.x1-b.x0)*(b.z1-b.z0);
            b.form=box?Form.Box:Form.Polygon;
            // Slab paths are generated in absolute mm to keep matching edges
            // coincident. Authored solid profiles retain their normalized path.
            b.path=box?null:loop.SelectMany(p=>new[]{p.x,p.z}).ToArray();
            keep.Add(b);
        }

        // A safe rectangle for the walk start. The bounding box of a triangle
        // next to a stair may itself have its centre over the opening.
        public Room WalkArea()
        {
            var r=new Room{id=source,x0=x0,x1=x1,z0=z0,z1=z1};
            if(!Shaped)return r;
            int n=path.Length/2;
            double x=0,z=0;
            for(int i=0;i<path.Length;i+=2){x+=path[i];z+=path[i+1];}
            x/=n;z/=n;
            double half=double.MaxValue;
            for(int i=0;i<path.Length;i+=2)
            {
                int j=(i+2)%path.Length;
                double dx=path[j]-path[i],dz=path[j+1]-path[i+1];
                half=Math.Min(half,(dx*(z-path[i+1])-dz*(x-path[i]))/(Math.Abs(dx)+Math.Abs(dz)));
            }
            // A curved recess can put the vertex average outside the room.
            // Sample actual interior points and inscribe a square inside the
            // clearance circle. Keep the legacy fast path for simple slabs.
            if(half<350)
            {
                var face=r;face.contour=path;
                for(int i=1;i<16;i++)
                for(int k=1;k<16;k++)
                {
                    int px=x0+(x1-x0)*i/16,pz=z0+(z1-z0)*k/16;
                    if(!face.ContainsPoint(px,pz))continue;
                    var q=new PlanPoint(px,pz);
                    double gap=double.MaxValue;
                    for(int m=0;m<path.Length;m+=2)
                    {
                        int j=(m+2)%path.Length;
                        var a=new PlanPoint(path[m],path[m+1]);
                        var d=new PlanPoint(path[j],path[j+1])-a;
                        double t=Math.Max(0,Math.Min(1,(q-a).Dot(d)/Math.Max(1,d.Dot(d))));
                        gap=Math.Min(gap,(q-a-d*t).Length);
                    }
                    if(gap/Math.Sqrt(2)>half){half=gap/Math.Sqrt(2);x=px;z=pz;}
                }
            }
            int h=Math.Max(0,(int)half);
            r.x0=(int)x-h;r.x1=(int)x+h;r.z0=(int)z-h;r.z1=(int)z+h;
            return r;
        }

        static IEnumerable<Block> Slab(Block slab,IEnumerable<Room> holes)
        {
            var parts=new List<Block>{slab};
            if(holes!=null)
            foreach(var r in holes)
            {
                var next=new List<Block>();
                foreach(var b in parts) ClipSlab(b,r,next);
                parts=next;
            }
            return parts;
        }

        // Use the same clipped polygons for the plan readout and for the mesh.
        // Summing the nominal hole sizes double counts overlapping openings.
        static long PlanArea(Block b)
        {
            if(!b.Shaped)return (long)(b.x1-b.x0)*(b.z1-b.z0);
            long twice=0;
            for(int i=0;i<b.path.Length;i+=2)
            {
                int j=(i+2)%b.path.Length;
                twice+=(long)b.path[i]*b.path[j+1]-(long)b.path[j]*b.path[i+1];
            }
            return Math.Abs(twice)/2;
        }
        internal static long Remainder(Room slab,IEnumerable<Room> holes)
        {
            var b=new Block(Part.Floor,slab.id,slab.x0,-100,slab.z0,slab.x1,0,slab.z1);
            if(slab.Profiled){b.form=Form.Polygon;b.path=slab.contour;}
            return Slab(b,holes).Sum(PlanArea);
        }

        static IEnumerable<Block> Uncut(Layout p)
        {
            const int h = Layout.Height, t = Layout.Half;
            if (p.solids != null) foreach (var box in p.solids) yield return box;
            var overhead=p.CeilingGaps().ToArray();
            foreach (var r in p.Floors)
            {
                Block Plate(Part kind,int bottom,int top)
                {
                    var slab=new Block(kind,r.id,r.x0,bottom,r.z0,r.x1,top,r.z1);
                    if(r.Profiled){slab.form=Form.Polygon;slab.path=r.contour;}
                    return slab;
                }
                foreach(var s in Slab(Plate(Part.Floor,-100,0),p.floorGaps)) yield return s;
                foreach(var s in Slab(Plate(Part.Ceiling,h-p.FinishAt(Part.Ceiling,r.id).drop,h+100),overhead)) yield return s;
            }
            if(p.HasShapes)
            {
                foreach(var band in p.WallBands())yield return band;
                yield break;
            }
            // Each vertex owns exactly one square, including T and four-way junctions.
            foreach (var c in p.corners)
                yield return new Block(Part.Joint,c.id, c.x-t,0,c.z-t,c.x+t,h,c.z+t);
            foreach (var w in p.walls)
            {
                Block Span(int from, int to, int bottom)
                {
                    var type = bottom == 0 ? Part.Wall : Part.Lintel;
                    return w.vertical
                        ? new Block(type,w.id, w.line-t,bottom,from,w.line+t,h,to)
                        : new Block(type,w.id, from,bottom,w.line-t,to,h,w.line+t);
                }
                int cursor = w.a+t;
                foreach (var d in p.openings.Where(o => o.wall == w.id).OrderBy(o => o.offset))
                {
                    if (w.a+d.Left > cursor) yield return Span(cursor,w.a+d.Left,0);
                    if (d.height < h) yield return Span(w.a+d.Left,w.a+d.Right,d.height);
                    cursor = w.a+d.Right;
                }
                if (cursor < w.b-t) yield return Span(cursor,w.b-t,0);
            }
            // Close only the outer half of the exposed slab edge. The room
            // tiles already own the inner half, including on recessed facades.
            int cap=p.hasUpper?Layout.StoreyRise:h+100;
            var border=new HashSet<int>();
            foreach(var w in p.walls.Where(w=>w.Exterior))
            {
                border.Add(w.start);border.Add(w.end);
                if(w.Length<=2*t)continue;
                int a=w.line-(w.minus==0?t:0),b=w.line+(w.plus==0?t:0);
                yield return w.vertical?new Block(Part.Wall,w.id,a,h,w.a+t,b,cap,w.b-t):
                    new Block(Part.Wall,w.id,w.a+t,h,a,w.b-t,cap,b);
            }
            foreach(var c in p.corners.Where(c=>border.Contains(c.id)))
            {
                var corner=new Block(Part.Joint,c.id,c.x-t,h,c.z-t,c.x+t,cap,c.z+t);
                foreach(var piece in Slab(corner,p.Floors))yield return piece;
            }
        }
    }
}
