using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace NaRoom
{
    // Millimetres, relative to this storey. A drag always starts at the last
    // committed pose. Test the whole path, not just the final mouse position.
    internal static class FurniturePlacement
    {
        const int Reach=120, Gap=4;
        internal static int SurfaceHeight(Furnishing t) =>
            Mathf.RoundToInt(FurnitureCard.BoundsOf(t).max.y*1000);
        static bool Table(Furnishing t) => FurnitureCard.Get(t.model).kind==1;
        internal static int Parent(Layout p,Furnishing f)
        {
            if(f.y<=0 || FurnitureCard.Get(f.model).kind!=3) return 0;
            int parent=0;
            float best=float.PositiveInfinity;
            foreach(var t in p.decor)
            {
                if(!Table(t) || Math.Abs(SurfaceHeight(t)-f.y)>4) continue;
                var q=FurnitureCard.Matrix(t).inverse.MultiplyPoint3x4(new Vector3(f.x,0,f.z)*.001f);
                var b=FurnitureCard.Get(t.model).mesh.bounds;
                float x=(q.x-b.center.x)/b.extents.x,z=(q.z-b.center.z)/b.extents.z;
                float dist=x*x+z*z;
                if(Mathf.Abs(x)>1.001f || Mathf.Abs(z)>1.001f || dist>=best ||
                    t.model=="pedestal" && dist>1.002f) continue;
                best=dist;parent=t.id;
            }
            return parent;
        }
        internal static HashSet<int> IncludingTops(Layout p,IEnumerable<int> keys)
        {
            var ids=new HashSet<int>(keys);
            if(p.decor.Any(t=>ids.Contains(t.id) && Table(t)))
                foreach(var f in p.decor) if(ids.Contains(Parent(p,f))) ids.Add(f.id);
            return ids;
        }
        internal static Furnishing[] Follow(Layout p,Furnishing table)
        {
            var items=new List<Furnishing>{table};
            if(!Table(table)) return items.ToArray();
            var before=p.decor.Find(f=>f.id==table.id);
            var delta=FurnitureCard.Matrix(table)*FurnitureCard.Matrix(before).inverse;
            foreach(var prop in p.decor)
            {
                if(Parent(p,prop)!=table.id) continue;
                var f=prop;
                var at=delta.MultiplyPoint3x4(new Vector3(f.x,f.y,f.z)*.001f);
                f.x=Mathf.RoundToInt(1000*at.x);f.z=Mathf.RoundToInt(1000*at.z);
                f.y=SurfaceHeight(table);
                f.yaw=(f.yaw+table.yaw-before.yaw)%360;
                items.Add(f);
            }
            return items.ToArray();
        }

        readonly struct Footprint
        {
            readonly Vector2 u,v;
            readonly float halfX,halfZ,low,high;
            internal readonly Vector2 center;
            internal Footprint(Furnishing f)
            {
                var b=FurnitureCard.Get(f.model).mesh.bounds;
                var a=Mathf.Deg2Rad*f.yaw;
                u=new Vector2(Mathf.Cos(a),-Mathf.Sin(a));v=new Vector2(-u.y,u.x);
                center=new Vector2(f.x,f.z)+f.scale*(u*b.center.x+v*b.center.z);
                halfX=b.extents.x*f.scale; halfZ=b.extents.z*f.scale;
                low=f.y+b.min.y*f.scale; high=f.y+b.max.y*f.scale;
            }
            internal int[] Outline()
            {
                var a=u*halfX;var b=v*halfZ;
                var points=new int[8];
                int i=0;
                foreach(var q in new[]{center-a-b,center+a-b,center+a+b,center-a+b})
                {
                    points[i++]=Mathf.RoundToInt(q.x);
                    points[i++]=Mathf.RoundToInt(q.y);
                }
                return points;
            }
            // The four separating axes give an open interval of forbidden
            // offsets even for a rotated footprint sliding past a wall end.
            static bool Clip(float d,float speed,float half,ref float min,ref float max)
            {
                if(Mathf.Abs(speed)<.00001f) return Mathf.Abs(d)<half-.01f;
                float t=-d/speed,r=half/Mathf.Abs(speed);
                min=Mathf.Max(min,t-r);max=Mathf.Min(max,t+r);
                return min<max;
            }
            internal bool Interval(Block b,int axis,Vector2 offset,out float min,out float max)
            {
                min=float.NegativeInfinity;max=float.PositiveInfinity;
                if((b.kind!=Part.Wall && b.kind!=Part.Joint && b.kind!=Part.Lintel && b.kind!=Part.Infill)
                    || low>=b.y1-.01f || high<=b.y0+.01f) return false;
                float x=(b.x1-b.x0)*.5f,z=(b.z1-b.z0)*.5f;
                var d=center+offset-new Vector2(b.x0+x,b.z0+z);
                return Clip(d.x,axis==0?1:0,x+halfX*Mathf.Abs(u.x)+halfZ*Mathf.Abs(v.x),ref min,ref max)
                    && Clip(d.y,axis==1?1:0,z+halfX*Mathf.Abs(u.y)+halfZ*Mathf.Abs(v.y),ref min,ref max)
                    && Clip(Vector2.Dot(d,u),u[axis],halfX+x*Mathf.Abs(u.x)+z*Mathf.Abs(u.y),ref min,ref max)
                    && Clip(Vector2.Dot(d,v),v[axis],halfZ+x*Mathf.Abs(v.x)+z*Mathf.Abs(v.y),ref min,ref max);
            }
        }

        static void Solve(Footprint[] parts,Block[] walls,int axis,ref Vector2 move,int wanted,bool magnet,bool sweep)
        {
            float min=float.NegativeInfinity,max=float.PositiveInfinity;
            float correction=0;
            foreach(var p in parts)
            foreach(var wall in walls)
            {
                if(!p.Interval(wall,axis,move,out float a,out float b)) continue;
                // Only use a wall's normal for attraction, not the short end
                // of a split wall or the inside edge of a doorway.
                bool face=axis==0?wall.x1-wall.x0<=Layout.Thickness && wall.z1-wall.z0>Layout.Thickness:
                    wall.z1-wall.z0<=Layout.Thickness && wall.x1-wall.x0>Layout.Thickness;
                if(a>=-.01f)
                {
                    if(sweep || face && magnet) max=Mathf.Min(max,a-(face?Gap:0));
                }
                else if(b<=.01f)
                {
                    if(sweep || face && magnet) min=Mathf.Max(min,b+(face?Gap:0));
                }
                else if(!sweep && face)
                {
                    float step=Mathf.Abs(a)<b?a-Gap:b+Gap;
                    if(Mathf.Abs(step)>Mathf.Abs(correction)) correction=step;
                }
            }
            if(min>max) return;
            float at=wanted+correction;
            if(sweep) at=Mathf.Clamp(at,min,max);
            if(magnet && correction==0 && Mathf.Min(max-at,at-min)<=Reach)
                at=max-at<at-min?max:min;
            move[axis]=at<0?Mathf.Ceil(at):Mathf.Floor(at);
            if(at==min) move[axis]=Mathf.Ceil(at);
            if(at==max) move[axis]=Mathf.Floor(at);
        }
        // Sweep just the moving wall from the original plan. A fast drag can
        // cross the entire depth of a narrow cabinet in one mouse event.
        internal static Layout MoveWall(Layout source,int id,int delta,out Furnishing[] displaced)
        {
            displaced=null;
            var result=source.Push(id,delta);
            if(delta==0 || result.decor.Count==0)return result;
            var wall=source.GetWall(id);
            int axis=wall.vertical?0:1;
            var walls=Block.Build(result).Where(b=>b.kind==Part.Wall || b.kind==Part.Lintel ||
                b.kind==Part.Infill || b.kind==Part.Joint).ToArray();
            var moving=walls.Where(b=>b.source==id && b.kind!=Part.Joint).ToArray();
            var updates=new List<Furnishing>();
            foreach(var item in result.decor)
            {
                if(Parent(result,item)!=0)continue;
                var set=Follow(result,item);
                int step=0;
                foreach(var member in set)
                {
                    var footprint=new Footprint(member);
                    foreach(var block in moving)
                    {
                        if(!footprint.Interval(block,axis,Vector2.zero,out float a,out float b))continue;
                        if(delta>0 && b>0 && b<=delta+.01f)step=Math.Max(step,Mathf.CeilToInt(b)+Gap);
                        if(delta<0 && a<0 && a>=delta-.01f)step=Math.Min(step,Mathf.FloorToInt(a)-Gap);
                    }
                }
                if(step==0)continue;
                for(int i=0;i<set.Length;i++)
                {
                    if(axis==0)set[i].x+=step;else set[i].z+=step;
                }
                CheckFloor(result,set);
                try{Check(set,walls);}
                catch(LayoutError){throw new LayoutError("家具已抵住另一面墙，请先挪开家具。");}
                updates.AddRange(set);
            }
            if(updates.Count==0)return result;
            var moved=updates.ToArray();
            var next=result.Furnish(moved,true);
            displaced=moved;
            return next;
        }
        internal static void CheckFloor(Layout p,IEnumerable<Furnishing> set)
        {
            if(p.floorGaps.Count==0)return;
            foreach(var item in set)
                if(item.y==0)p.CheckSupport(item,new Footprint(item).Outline());
        }
        internal static void Check(IEnumerable<Furnishing> items,Block[] walls)
        {
            foreach(var f in items)
            {
                var p=new Footprint(f);
                foreach(var wall in walls)
                    if(p.Interval(wall,0,Vector2.zero,out float a,out float b) && a<-.01f && b>.01f)
                        throw new LayoutError("这里放不下，家具会穿墙。请移动、旋转或缩小后再试。");
            }
        }
        internal static void Fit(Furnishing[] items,Block[] walls,bool magnet,bool sweep,ref int dx,ref int dz)
        {
            var parts=items.Select(f=>new Footprint(f)).ToArray();
            var move=Vector2.zero;
            Solve(parts,walls,0,ref move,dx,magnet,sweep);
            Solve(parts,walls,1,ref move,dz,magnet,sweep);
            dx=(int)move.x;dz=(int)move.y;
            for(int i=0;i<items.Length;i++){items[i].x+=dx;items[i].z+=dz;}
            Check(items,walls);
        }
    }
}
