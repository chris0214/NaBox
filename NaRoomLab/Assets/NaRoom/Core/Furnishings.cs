using System;
using System.Collections.Generic;
using System.Linq;
namespace NaRoom
{
    [Serializable] public struct Furnishing
    {
        public int id,x,y,z,yaw,scale;
        public string model;
        public bool noCollision,noSeat;
        public Furnishing Placed(int dx,int dy,int dz,int angle,int factor)
        {
            var item=this;
            double a=angle*Math.PI/180,c=Math.Cos(a)*factor/1000,s=Math.Sin(a)*factor/1000;
            item.x=dx+(int)Math.Round(x*c+z*s);
            item.z=dz+(int)Math.Round(z*c-x*s);
            item.y=dy+(int)Math.Round(y*factor/1000.0);
            item.yaw=(yaw+angle)%360;
            item.scale=(int)Math.Round(scale*factor/1000.0);
            return item;
        }
    }

    public sealed partial class Layout
    {
        public List<Furnishing> decor=new List<Furnishing>();
        void StorePiece(Furnishing f)
        {
            if(string.IsNullOrEmpty(f.model) || f.scale<100 || f.scale>5000 ||
               Math.Abs((long)f.x)>Limit || Math.Abs((long)f.y)>Limit || Math.Abs((long)f.z)>Limit)
                throw new LayoutError("家具超出范围，缩放支持 10% 至 500%。");
            if(decor.Any(m=>m.model==f.model && m.x==f.x && m.z==f.z && m.y==f.y))
                throw new LayoutError("这里已有同款家具，请向旁边挪一点。");
            CheckSupport(f);
            decor.Add(f);
        }
        // Editor previews supply the oriented base. Headless layouts only
        // know the placement pivot until the mesh has been resolved.
        public void CheckSupport(Furnishing f,int[] footprint=null)
        {
            if(f.y!=0 || floorGaps.Count==0)return;
            var slab=footprint==null?default:OpeningBounds(footprint);
            foreach(var gap in floorGaps)
                if(gap.ContainsPoint(f.x,f.z) || slab.Area>0 && slab.x0<gap.x1 && slab.x1>gap.x0 &&
                    slab.z0<gap.z1 && slab.z1>gap.z0 && Block.Remainder(slab,new[]{gap})<slab.Area)
                    throw new LayoutError(gap.id==0?"这里是楼梯口，请移到旁边的地板上。":"这里是挑空，请移到旁边的地板上。");
        }
        public Layout Furnish(IEnumerable<Furnishing> furniture,bool replace=false)
        {
            var p=Copy();
            foreach(var item in furniture)
            {
                var f=item;
                if(replace && p.decor.RemoveAll(m=>m.id==item.id)!=1) throw new LayoutError("请重新选中家具。");
                if(!replace) f.id=p.nextId++;
                p.StorePiece(f);
            }
            return p;
        }
        public Layout ClearFurniture(IEnumerable<int> keys)
        {
            var ids=new HashSet<int>(keys);
            var p=Copy();
            if(ids.Count==0 || p.decor.RemoveAll(m=>ids.Contains(m.id))!=ids.Count)
                throw new LayoutError("请选择要移除的家具。");
            return p;
        }
    }
}
