using System;
using System.Collections.Generic;
using System.Linq;

namespace NaRoom
{
    // Dimensions are in millimetres, in the two axes of the original face.
    // Zero depth means through. The normal coordinate follows the host.
    [Serializable]
    public struct Cutout
    {
        public int id,host,axis,left,right,bottom,top,depth;
        public bool wall,positive;
        public int[] targets;
        public Aperture shape;
        public int[] path;
        public int U => axis==0?2:0;
        public int V => axis==1?2:1;
        public int Width => right-left;
        public int Height => top-bottom;
        public int Plane(Block b) => positive?b.Max(axis):b.Min(axis);
        public bool Affects(int source) => host==source || targets!=null && Array.IndexOf(targets,source)>=0;
        public void Offset(int du,int dv)
        {
            left+=du; right+=du; bottom+=dv; top+=dv;
        }
        public bool Overlaps(Block b) => left<b.Max(U) && right>b.Min(U) && bottom<b.Max(V) && top>b.Min(V);

        public Block Volume(Block b)
        {
            b.Set(U,false,left); b.Set(U,true,right);
            b.Set(V,false,bottom); b.Set(V,true,top);
            if(depth>0)
            {
                int d=Math.Min(depth,b.Max(axis)-b.Min(axis));
                b.Set(axis,!positive,Plane(b)+(positive?-d:d));
            }
            return b;
        }
    }

    public sealed partial class Layout
    {
        public List<Cutout> cuts=new List<Cutout>();

        public Block Host(Cutout c)
        {
            if(!c.wall) return Solid(c.host);
            var w=GetWall(c.host);
            if(w.free)
            {
                if(c.axis!=2 || c.depth!=0 || c.shape!=Aperture.Rectangle)
                    throw new LayoutError("弧墙和斜墙支持矩形贯穿门窗，请选择门或窗。");
                if(w.Length<=Thickness)throw new LayoutError("这段墙太短，请换一段墙。");
                return new Block(Part.Wall,w.id,Half,0,-Half,w.Length-Half,Height,Half);
            }
            if(c.axis!=(w.vertical?0:2)) throw new LayoutError("请在墙的正面或背面画洞。");
            if(w.Length<=Thickness) throw new LayoutError("墙角之间没有空位，请换一段墙。");
            return w.vertical
                ? new Block(Part.Wall,w.id,w.line-Half,0,w.a+Half,w.line+Half,Height,w.b-Half)
                : new Block(Part.Wall,w.id,w.a+Half,0,w.line-Half,w.b-Half,Height,w.line+Half);
        }

        public Layout RemoveCut(int id)
        {
            var p=Copy();
            if(p.cuts.RemoveAll(c=>c.id==id)==0) throw new LayoutError("请重新选择洞口。");
            p.PruneFixtures();
            return p;
        }

        // Retain the original Cut call convention for existing procedural examples.
        public Layout Cut(int id,int axis,int a0,int a1,int b0,int b1)
        {
            if(axis!=2) { (a0,b0)=(b0,a0); (a1,b1)=(b1,a1); }
            return SetCut(new Cutout {host=id,axis=axis,positive=true,
                left=Math.Min(a0,a1),right=Math.Max(a0,a1),bottom=Math.Min(b0,b1),top=Math.Max(b0,b1)});
        }

        public Layout SetCut(Cutout c)
        {
            if(c.axis<0 || c.axis>2 || c.depth<0 || c.depth>Limit*2 || (c.depth>0 && c.depth<10))
                throw new LayoutError("深度至少 1 厘米，填 0 可挖穿。");
            var p=Copy();
            int idx=c.id==0 ? -1 : p.cuts.FindIndex(k=>k.id==c.id);
            if(c.id!=0 && idx<0) throw new LayoutError("请重新选择洞口。");
            if(c.id==0) c.id=p.nextId++;
            var h=Host(c);
            if(h.Shaped) throw new LayoutError("请在未旋转的长方体或墙面上开洞。");
            if(c.shape==Aperture.Polygon) CheckLoop(c.path);
            if(c.shape!=Aperture.Rectangle && (c.depth!=0 || p.fixtures.Any(f=>f.anchor==c.id)))
                throw new LayoutError("异形洞支持贯穿，请先卸下矩形门窗。");
            var group=new List<Block>{h};
            if(!c.wall)
            {
                // Never reach a disconnected object or a second layer behind the face.
                for(int i=0;i<group.Count;i++)
                foreach(var b in solids)
                {
                    if(b.Shaped || c.Plane(b)!=c.Plane(h) || !c.Overlaps(b) || group.Any(a=>a.source==b.source)) continue;
                    var a=group[i];
                    int du=Math.Min(a.Max(c.U),b.Max(c.U))-Math.Max(a.Min(c.U),b.Min(c.U));
                    int dv=Math.Min(a.Max(c.V),b.Max(c.V))-Math.Max(a.Min(c.V),b.Min(c.V));
                    if(du==0 && dv>0 && c.bottom<Math.Min(a.Max(c.V),b.Max(c.V)) && c.top>Math.Max(a.Min(c.V),b.Min(c.V)) ||
                       dv==0 && du>0 && c.left<Math.Min(a.Max(c.U),b.Max(c.U)) && c.right>Math.Max(a.Min(c.U),b.Min(c.U)))
                        group.Add(b);
                }
            }
            group.RemoveAll(b=>!c.Overlaps(b));
            if(group.Count==0) throw new LayoutError("洞口要留在原来的面上。");
            c.host=group[0].source;
            c.targets=group.Select(b=>b.source).ToArray();
            int u0=group.Min(b=>b.Min(c.U)),u1=group.Max(b=>b.Max(c.U));
            int v0=group.Min(b=>b.Min(c.V)),v1=group.Max(b=>b.Max(c.V));
            if(idx>=0 && (c.left<u0 || c.right>u1 || c.bottom<v0 || c.top>v1))
                throw new LayoutError("已到边缘，往回拖一点。");
            c.left=Math.Max(u0,c.left); c.right=Math.Min(u1,c.right);
            c.bottom=Math.Max(v0,c.bottom); c.top=Math.Min(v1,c.top);
            if(c.Width<10 || c.Height<10) throw new LayoutError("请拉出一个矩形，宽高至少 1 厘米。");
            if(c.depth>=group.Max(b=>b.Max(c.axis)-b.Min(c.axis))) c.depth=0;
            if(idx<0) p.cuts.Add(c); else p.cuts[idx]=c;
            if(c.bottom!=0 && p.fixtures.Any(f=>f.anchor==c.id && f.kind==FixtureKind.Door))
                throw new LayoutError("门洞需要落地，先移除门再调整底边。");
            if(p.fixtures.Any(f=>f.anchor==c.id) && (c.depth!=0 || c.Width<200 || c.Height<200))
                throw new LayoutError("这个洞口已装框，请先移除构件，再改凹槽或继续缩小。");
            p.ValidateCuts();
            return p;
        }

        bool IntersectsOtherCut(Cutout cut)
        {
            foreach(var id in cut.targets)
            {
                var host=cut.wall?Host(cut):Solid(id);
                if(cuts.Any(other=>other.id!=cut.id && other.Affects(id) &&
                    Overlap(cut.Volume(host),other.Volume(host)))) return true;
            }
            return false;
        }

        void ValidateCuts()
        {
            if(cuts.Count==0) return;
            foreach(var c in cuts)
            {
                var h=Host(c);
                // Free rectangular cuts may overlap, but frames own the aperture,
                // including each fragment of a cut through adjoining whiteboxes.
                if(fixtures.Any(f=>f.Frame && f.anchor==c.id) && IntersectsOtherCut(c))
                    throw new LayoutError("洞口与门窗重叠，请缩小或移开。");
                if(c.shape!=Aperture.Rectangle)
                {
                    if(c.targets.Length!=1) throw new LayoutError("异形洞请留在单个物件上。");
                    if(cuts.Any(k=>k.id!=c.id && k.Affects(c.host) && Overlap(k.Volume(h),c.Volume(h))))
                        throw new LayoutError("异形切口与现有洞口相交。");
                }
                if(c.wall)
                {
                    if(c.left<h.Min(c.U) || c.right>h.Max(c.U) || c.top>Height || c.bottom<0)
                        throw new LayoutError("墙角碰到了洞口，请先移动洞口。",c.id);
                    var w=GetWall(c.host);
                    if(w.free)CheckReveal(w,c.left,c.right,c.id);
                    if(openings.Any(d=>d.wall==w.id && c.bottom<d.height && c.left<w.a+d.Right && c.right>w.a+d.Left))
                        throw new LayoutError("这里已有门，请移开洞口或先封门。");
                }
                else
                {
                    var group=solids.Where(b=>c.Affects(b.source)).ToArray();
                    if(group.Any(b=>!c.Overlaps(b) || c.Plane(b)!=c.Plane(h)) ||
                        group.Min(b=>b.Min(c.U))>c.left || group.Max(b=>b.Max(c.U))<c.right ||
                        group.Min(b=>b.Min(c.V))>c.bottom || group.Max(b=>b.Max(c.V))<c.top)
                        throw new LayoutError("这次修改会截断洞口，请先把洞口移开。");
                }
            }
            var seen=new HashSet<int>();
            foreach(var b in Block.Build(this))
            {
                if(b.kind!=Part.Wall && b.kind!=Part.Solid && b.kind!=Part.Lintel) continue;
                seen.Add(b.source);
            }
            foreach(var c in cuts)
                if(!seen.Contains(c.host) || c.targets.Any(t=>!seen.Contains(t)))
                    throw new LayoutError("切口会整块挖掉物体，请缩小范围或改用删除。");
        }

        void RehostCuts(List<Wall> input)
        {
            for(int i=0;i<cuts.Count;i++)
            {
                var c=cuts[i];
                if(!c.wall) continue;
                var prior=input.Find(s=>s.id==c.host);
                var w=walls.Find(s=>s.vertical==prior.vertical && s.line==prior.line &&
                    c.left>=s.a+Half && c.right<=s.b-Half);
                if(prior.id==0 || w.id==0) throw new LayoutError("这条墙会穿过洞口，请把墙端移到洞口外至少 0.08 m。",c.id);
                c.host=w.id;
                c.targets=new[]{w.id};
                cuts[i]=c;
            }
            ValidateCuts();
        }
    }
}
