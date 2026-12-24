using System;
using System.Linq;

namespace NaRoom
{
    public sealed partial class Layout
    {
        public Block Solid(int id)
        {
            int i=solids.FindIndex(s=>s.source==id);
            if(i<0) throw new LayoutError("这个白盒已改变，请重新选择。");
            return solids[i];
        }

        public Layout RemoveSolid(int id)
        {
            var p=Copy();
            if(p.solids.RemoveAll(s=>s.source==id)==0) throw new LayoutError("请选择白盒。");
            p.cuts.RemoveAll(c=>!c.wall && c.host==id && c.targets.Length==1);
            for(int i=0;i<p.cuts.Count;i++)
            {
                var c=p.cuts[i];
                if(c.wall || !c.Affects(id)) continue;
                c.targets=c.targets.Where(t=>t!=id).ToArray();
                c.host=c.targets[0];
                var left=p.solids.Where(q=>c.Affects(q.source));
                c.left=Math.Max(c.left,left.Min(q=>q.Min(c.U)));
                c.right=Math.Min(c.right,left.Max(q=>q.Max(c.U)));
                c.bottom=Math.Max(c.bottom,left.Min(q=>q.Min(c.V)));
                c.top=Math.Min(c.top,left.Max(q=>q.Max(c.V)));
                p.cuts[i]=c;
            }
            p.PruneFixtures();
            p.FollowRoofs();
            return p;
        }

        public Layout Box(int x0,int z0,int x1,int z1,int height,int bottom=0)
        {
            var p=Copy();
            var box=new Block(Part.Solid,p.nextId++,Math.Min(x0,x1),bottom,Math.Min(z0,z1),
                Math.Max(x0,x1),bottom+height,Math.Max(z0,z1));
            p.AddSolid(box);
            p.FollowRoofs();
            return p;
        }

        // The brush takes a single copy per stroke. Crossing an occupied cell
        // skips it, without changing its id, attached cuts, or neighbours.
        public Layout PaintBoxes(System.Collections.Generic.IEnumerable<Block> cells)
        {
            var p=Copy();
            foreach(var cell in cells)
            {
                if(cell.kind!=Part.Solid) throw new LayoutError("只能绘制白盒。");
                if(p.solids.Any(b=>Overlap(b,cell))) continue;
                var next=cell;next.source=p.nextId++;next.painted=true;
                p.AddSolid(next);
            }
            if(p.nextId==nextId) return this;
            p.FollowRoofs();
            return p;
        }

        static bool Overlap(Block b,Block s)
        {
            if(b.y0>=s.y1 || b.y1<=s.y0) return false;
            if(b.yaw==0 && s.yaw==0) return b.x0<s.x1 && b.x1>s.x0 && b.z0<s.z1 && b.z1>s.z0;
            // Test the four separating axes of the oriented footprints.
            double dx=(b.x0+b.x1-s.x0-s.x1),dz=(b.z0+b.z1-s.z0-s.z1);
            double Extent(Block a,double angle)
            {
                double d=angle+a.yaw*Math.PI/180;
                return Math.Abs(Math.Cos(d))*(a.x1-a.x0)+Math.Abs(Math.Sin(d))*(a.z1-a.z0);
            }
            foreach(int yaw in new[]{b.yaw,s.yaw})
            for(int i=0;i<2;i++)
            {
                double angle=(i*90-yaw)*Math.PI/180;
                if(Math.Abs(Math.Cos(angle)*dx+Math.Sin(angle)*dz)>=Extent(b,angle)+Extent(s,angle)-.0001) return false;
            }
            return true;
        }

        public Layout OnFace(int axis,bool positive,int plane,int u0,int v0,int u1,int v1,int depth)
        {
            return PaintFaceBox(FaceBox(axis,positive,plane,u0,v0,u1,v1,depth));
        }
        Layout PaintFaceBox(Block b)=>Box(b.x0,b.z0,b.x1,b.z1,b.y1-b.y0,b.y0);
        public static Block FaceBox(int axis,bool positive,int plane,int u0,int v0,int u1,int v1,int depth)
        {
            if(axis<0 || axis>2 || depth<10 || depth>2*Limit || Math.Abs((long)plane)>Limit ||
               Math.Abs((long)u0)>Limit || Math.Abs((long)u1)>Limit || Math.Abs((long)v0)>Limit || Math.Abs((long)v1)>Limit)
                throw new LayoutError("超出白盒绘制范围。");
            var b=new Block{kind=Part.Solid};
            int u=axis==0?2:0,v=axis==1?2:1;
            b.Set(axis,!positive,plane);b.Set(axis,positive,plane+(positive?depth:-depth));
            b.Set(u,false,Math.Min(u0,u1));b.Set(u,true,Math.Max(u0,u1));
            b.Set(v,false,Math.Min(v0,v1));b.Set(v,true,Math.Max(v0,v1));
            return b;
        }

        // Turn the selected mass into walls in a single undoable edit. Only
        // reuse the plan footprint. All rooms on the storey share one height.
        public Layout RoomFromBox(int id)
        {
            var b=Solid(id);
            if(b.Shaped) throw new LayoutError("只能将未旋转的长方体转成房间。");
            if(b.y0!=0) throw new LayoutError("只有从地面开始的白盒能变成房间。");
            if(cuts.Any(c=>!c.wall && c.Affects(id)))
                throw new LayoutError("这个白盒带有切洞。请先填回洞口，再转为房间。");
            int Edge(bool vertical,int edge,int side)
            {
                // A box may have been drawn from the visible face of an existing
                // wall. Share its centreline so the seam does not form a sliver.
                int a=vertical?b.z0:b.x0, end=vertical?b.z1:b.x1;
                int center=edge+side*Half;
                return walls.Any(w=>w.vertical==vertical && w.line==center && w.b>a && w.a<end)?center:edge;
            }
            int x=Edge(true,b.x0,-1),z=Edge(false,b.z0,-1);
            int right=Edge(true,b.x1,1),back=Edge(false,b.z1,1);
            return RemoveSolid(id).Add(x,z,right,back);
        }

        public Layout Slide(int id,int dx,int dz)
        {
            if (dx==0 && dz==0) return this;
            var b=Solid(id);
            var p=Copy();
            p.solids.RemoveAll(s=>s.source==id);
            for(int i=0;i<p.cuts.Count;i++)
            {
                var c=p.cuts[i];
                if(c.wall || !c.Affects(id)) continue;
                if(c.targets.Length>1) throw new LayoutError("洞口跨过多个白盒，请先移开洞口。");
                c.Offset(c.U==0?dx:dz,c.V==2?dz:0);
                p.cuts[i]=c;
            }
            b.x0+=dx; b.x1+=dx; b.z0+=dz; b.z1+=dz;
            p.AddSolid(b);
            p.FollowRoofs();
            return p;
        }

        void AddSolid(Block s)
        {
            for(int axis=0;axis<3;axis++)
                if(s.Max(axis)>Limit || s.Min(axis)<-Limit || s.Max(axis)-s.Min(axis)<10)
                    throw new LayoutError("白盒每条边至少 1 厘米。");
            if(s.form==Form.Chamfer && Math.Min(s.x1-s.x0,s.z1-s.z0)<=2*s.bevel)
                throw new LayoutError("请先减小倒角宽度。");
            if(solids.Any(b=>Overlap(b,s)))
                throw new LayoutError("这里已有白盒，请贴着它的面继续搭建。");
            solids.Add(s);
        }

        // Axis 0,1,2 = X,Y,Z. Delta is in world coordinates, independent of the camera.
        public Layout Face(int id,int axis,bool positive,int delta,bool extrude)
        {
            if(delta==0) return this;
            if (axis<0 || axis>2 || Math.Abs((long)delta)>Limit*2) throw new LayoutError("拉伸超出范围。");
            var s=Solid(id);
            var p=Copy();
            int start=positive?s.Max(axis):s.Min(axis);
            if (extrude)
            {
                if(s.Shaped) throw new LayoutError("异形块请用多选复制，或直接拉顶面。");
                if (positive!=(delta>0)) throw new LayoutError("按住 Shift 向外拉，创建新的白盒。");
                s.Set(axis,!positive,start);
                s.source=p.nextId++;
            }
            else p.solids.RemoveAll(b=>b.source==id);
            s.painted=false;
            s.Set(axis,positive,start+delta);
            p.AddSolid(s);
            p.ValidateCuts();
            p.FollowRoofs();
            return p;
        }

    }
}
