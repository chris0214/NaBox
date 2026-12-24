using System;
using System.Collections.Generic;
using System.Linq;

namespace NaRoom
{
    public sealed partial class Layout
    {
        public Layout SizeBox(int id,int width,int height,int depth)
        {
            if(width<10 || height<10 || depth<10 || Math.Max(width,Math.Max(height,depth))>2*Limit)
                throw new LayoutError("长宽高至少 10 毫米。");
            var b=Solid(id);
            if(b.x1-b.x0==width && b.y1-b.y0==height && b.z1-b.z0==depth) return this;
            b.x1=b.x0+width;b.y1=b.y0+height;b.z1=b.z0+depth;b.painted=false;
            var p=Copy();
            p.solids.RemoveAll(s=>s.source==id);
            p.AddSolid(b);p.ValidateCuts();p.FollowRoofs();
            return p;
        }

        // Source coordinates are immutable during a gesture. Move the whole set
        // out of the collision test first, including shared cuts and doorways.
        public Layout ShiftSet(IEnumerable<int> selection,int dx,int dz,bool copy,out int[] result)
        {
            var ids=new HashSet<int>(selection);
            if(ids.Count==0 || Math.Abs((long)dx)>2*Limit || Math.Abs((long)dz)>2*Limit)
                throw new LayoutError("请选择物件，或缩短移动距离。");
            if(dx==0 && dz==0) throw new LayoutError("请向旁边移开一格。");
            var p=Copy();
            var boxes=solids.Where(s=>ids.Contains(s.source)).ToArray();
            var items=fixtures.Where(f=>ids.Contains(f.id)).ToArray();
            var furniture=decor.Where(f=>ids.Contains(f.id)).ToArray();
            if(boxes.Length+items.Length+furniture.Length!=ids.Count) throw new LayoutError("选中的物件已改变。");
            var map=new Dictionary<int,int>();
            int Key(int id)
            {
                if(!map.TryGetValue(id,out int k)) map[id]=k=copy?p.nextId++:id;
                return k;
            }
            var links=cuts.Where(c=>!c.wall && c.targets.Any(ids.Contains)).ToArray();
            foreach(var c in links)
            {
                if(c.targets.Any(t=>!ids.Contains(t))) throw new LayoutError("跨块洞要连同相邻白盒一起选。");
                if(fixtures.Any(f=>f.anchor==c.id)) throw new LayoutError("请先卸下白盒洞口上的门窗。");
            }
            if(!copy)
            {
                p.solids.RemoveAll(b=>ids.Contains(b.source));
                p.cuts.RemoveAll(c=>links.Any(l=>l.id==c.id));
                p.fixtures.RemoveAll(f=>ids.Contains(f.id));
                var frames=new HashSet<int>(items.Where(f=>f.Frame).Select(f=>f.anchor));
                p.openings.RemoveAll(o=>frames.Contains(o.id));
                p.cuts.RemoveAll(c=>frames.Contains(c.id));
            }
            foreach(var source in boxes)
            {
                var b=source;b.source=Key(b.source);
                b.x0+=dx;b.x1+=dx;b.z0+=dz;b.z1+=dz;
                p.AddSolid(b);
            }
            foreach(var source in links)
            {
                var c=source;c.host=Key(c.host);c.id=Key(c.id);
                c.targets=c.targets.Select(Key).ToArray();
                c.Offset(c.U==0?dx:dz,c.V==2?dz:0);p.cuts.Add(c);
            }
            foreach(var original in items)
            {
                var f=original;f.id=Key(original.id);
                if(f.kind==FixtureKind.Skirt || f.roofScope!=0)
                    throw new LayoutError("跟随房间的构件请单独调整。屋顶可先解除贴合。");
                if(f.Frame)
                {
                    var d=openings.Find(o=>o.id==f.anchor);
                    var c=cuts.Find(k=>k.id==f.anchor);
                    if(d.id==0 && !c.wall) throw new LayoutError("白盒上的门窗请单独编辑。");
                    var wall=GetWall(d.id!=0?d.wall:c.host);
                    int step=wall.Along(dx,dz);
                    if(wall.free)
                    {
                        int mid=d.id!=0?d.offset:c.left+c.Width/2;
                        step=(int)Math.Round(wall.Station(wall.OnWall(mid)+new PlanPoint(dx,dz)))-mid;
                    }
                    if(step==0 || !wall.free && wall.Normal(dx,dz)!=0) throw new LayoutError("请沿门窗所在墙面移动。");
                    f.anchor=Key(f.anchor);
                    if(d.id!=0) {d.offset+=step;d.id=f.anchor;p.Insert(d);}
                    else {c.id=f.anchor;c.Offset(step,0);p.cuts.Add(c);}
                }
                else
                {
                    f.x+=dx;f.endX+=dx;f.z+=dz;f.endZ+=dz;
                    if(Math.Abs(f.x)>Limit || Math.Abs(f.z)>Limit || Math.Abs(f.endX)>Limit || Math.Abs(f.endZ)>Limit)
                        throw new LayoutError("超出绘制范围。");
                }
                p.CheckPlacement(f);
                p.fixtures.Add(f);
            }
            p.ValidateCuts();p.FollowRoofs();
            if(!copy) p.decor.RemoveAll(a=>ids.Contains(a.id));
            foreach(var item in furniture)
            {
                var f=item;f.id=Key(item.id);f.x+=dx;f.z+=dz;
                p.StorePiece(f);
            }
            result=ids.Select(Key).ToArray();
            return p;
        }
    }
}
