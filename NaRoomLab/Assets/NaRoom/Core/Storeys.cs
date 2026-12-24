using System;
using System.Collections.Generic;
using System.Linq;

namespace NaRoom
{
    public sealed partial class Layout
    {
        // 2.8 m clear, 100 mm ceiling and 100 mm upper slab.
        public const int StoreyRise=Height+200;
        public bool hasUpper;
        public List<Room> floorGaps=new List<Room>(), voids=new List<Room>();
        public long FloorArea(Room room)=>floorGaps.Count==0?room.Area:
            Floors.Where(t=>t.id==room.id).Sum(t=>Block.Remainder(t,floorGaps));
        static bool Linked(Fixture f)=>f.kind==FixtureKind.Stairs && f.elevation==0 && !f.independent;

        public IEnumerable<Room> CeilingGaps()=>CeilingGaps(false);
        public IEnumerable<Room> CeilingGaps(bool onePerStair)
        {
            foreach(var r in voids) yield return r;
            if(!hasUpper) yield break;
            foreach(var f in fixtures)
            {
                if(!Linked(f))continue;
                foreach(var gap in StairGaps(f))
                {
                    yield return gap;
                    if(onePerStair)break;
                }
            }
        }

        // Follow the flights built by FixtureMesh.Staircase. Keep the top
        // riser flush with the slab. The 45 mm allowance is for side rails.
        static IEnumerable<Room> StairGaps(Fixture f,bool exit=false)
        {
            if(f.style==3 && !exit)
            {
                const int sides=24;
                double radius=(f.Run+60)/Math.Cos(Math.PI/sides);
                var circle=new int[2*sides];
                for(int i=0;i<sides;i++)
                {
                    double angle=(2*i+1)*Math.PI/sides;
                    circle[2*i]=f.x+(int)Math.Round(radius*Math.Cos(angle));
                    circle[2*i+1]=f.z+(int)Math.Round(radius*Math.Sin(angle));
                }
                yield return OpeningBounds(circle);
                yield break;
            }

            double dx=f.endX-f.x,dz=f.endZ-f.z,run=Math.Sqrt(dx*dx+dz*dz);
            if(run==0)throw new LayoutError("请先设置楼梯方向和长度。");
            double u=dx/run,v=dz/run,sign=f.reverse?-1:1;
            double half=f.width*.5,side=half+45;
            Room Span(double start,double end,double left,double right)
            {
                var points=new int[8];
                void Set(int index,double d,double offset)
                {
                    points[index]=f.x+(int)Math.Round(d*u+v*sign*offset);
                    points[index+1]=f.z+(int)Math.Round(d*v-u*sign*offset);
                }
                Set(0,start,left);Set(2,end,left);Set(4,end,right);Set(6,start,right);
                return OpeningBounds(points);
            }
            // Keep an open well between parallel runs. A quarter turn only
            // needs the landing plus a second perpendicular flight.
            double landing=run+f.width+45;
            if(exit)
            {
                // Follow the final flight. Allow for rounding at a diagonal slab edge.
                double w=Math.Min(220,half-10);
                if(f.style==1)yield return Span(run+half-w,run+half+w,half+run+5,half+run+450);
                else if(f.style==2)yield return Span(-450,-5,f.width+120-w,f.width+120+w);
                else if(f.style==3)yield return Span(run+80,run+520,-w,w);
                else yield return Span(run+5,run+450,-w,w);
                yield break;
            }
            yield return Span(0,f.style==0?run:landing,-side,side+(f.style==2?f.width+120:0));
            if(f.style==1)yield return Span(run-45,landing,side,half+run);
        }

        // A floor may have a concave outline. Reverse clipping would treat
        // its perimeter as a convex hole and reject stairs in either wing.
        bool Supported(Room gap)=>Floors.Sum(tile=>Block.Coverage(tile,gap))+.001>=gap.Area;
        static bool Obstructed(Room gap,IEnumerable<Room> obstacles)=>
            obstacles.Any(shape=>Block.Coverage(shape,gap)>.001);

        void CheckFootprint(Fixture stair)
        {
            foreach(var gap in StairGaps(stair))
                if(!Supported(gap))
                    throw new LayoutError("楼梯口超出房间了。请往里移或缩短楼梯，室外梯可取消「连接楼上」。");
        }

        // Check against actual floor tiles, including recesses in a stepped plan.
        public void CheckStairLinks(Layout upper)
        {
            var stairs=fixtures.Where(Linked).ToArray();
            if(stairs.Length==0)return;
            IEnumerable<Room> Walls(Layout plan)=>Block.Build(plan)
                .Where(b=>b.y0<Height && (b.kind==Part.Wall || b.kind==Part.Joint || b.kind==Part.Lintel))
                .Select(b=>new Room{x0=b.x0,x1=b.x1,z0=b.z0,z1=b.z1,contour=b.Shaped?b.path:null});
            var lowerWalls=Walls(this).ToArray();
            var upperWalls=Walls(upper).ToArray();
            var holes=CeilingGaps().ToArray();
            foreach(var stair in stairs)
            {
                CheckFootprint(stair);
                foreach(var gap in StairGaps(stair))
                {
                    if(!upper.Supported(gap))
                        throw new LayoutError("楼梯口超出楼上范围，请移到两层都有地板的位置。");
                    if(Obstructed(gap,lowerWalls) || Obstructed(gap,upperWalls))
                        throw new LayoutError("楼梯会穿过墙，请检查两层隔墙，或移动楼梯再试。");
                }
                var exit=StairGaps(stair,true).Single();
                if(!upper.Supported(exit) || Obstructed(exit,holes) || Obstructed(exit,upperWalls))
                    throw new LayoutError("楼梯出口没有落脚处，请在楼上出口前留出 45 厘米地板。");
            }
        }

        internal static Room OpeningBounds(int[] points)
        {
            var r=new Room{x0=int.MaxValue,z0=int.MaxValue,x1=int.MinValue,z1=int.MinValue};
            long twice=0;
            for(int i=0;i<points.Length;i+=2)
            {
                int x=points[i],z=points[i+1],j=(i+2)%points.Length;
                r.x0=Math.Min(r.x0,x);r.x1=Math.Max(r.x1,x);
                r.z0=Math.Min(r.z0,z);r.z1=Math.Max(r.z1,z);
                twice+=(long)x*points[j+1]-(long)z*points[j];
            }
            if(Math.Abs(twice)==2*r.Area)return r;
            if(twice<0)
                for(int i=0,j=points.Length-2;i<j;i+=2,j-=2)
                {
                    (points[i],points[j])=(points[j],points[i]);
                    (points[i+1],points[j+1])=(points[j+1],points[i+1]);
                }
            r.contour=points;r.enclosedArea=Math.Abs(twice)/2;
            return r;
        }

        // Choose an actual slab, not the bounding box of a room or atrium.
        public Room WalkStart()
        {
            var holes=CeilingGaps().ToArray();
            var floors=Block.Build(this).Where(b=>b.kind==Part.Floor)
                .Select(b=>b.WalkArea())
                .OrderByDescending(r=>r.id==rooms[0].id).ThenByDescending(r=>r.Area).ToList();
            foreach(var r in floors)
            {
                if(Math.Min(r.x1-r.x0,r.z1-r.z0)<700) continue;
                int x=(r.x0+r.x1)/2,z=(r.z0+r.z1)/2;
                if(solids.Any(b=>b.y1>0 && b.y0<1800 && x>b.x0-300 && x<b.x1+300 && z>b.z0-300 && z<b.z1+300)) continue;
                if(fixtures.Any(f=>f.kind==FixtureKind.Column && Math.Abs(f.x-x)<f.width/2+300 && Math.Abs(f.z-z)<f.width/2+300)) continue;
                if(holes.Any(g=>x>g.x0-300 && x<g.x1+300 && z>g.z0-300 && z<g.z1+300)) continue;
                return r;
            }
            if(floors.Count==0) throw new LayoutError("当前楼层没有地板，请先调整挑空范围。");
            return floors.OrderByDescending(r=>Math.Min(r.x1-r.x0,r.z1-r.z0)).First();
        }

        public Layout Void(int x0,int z0,int x1,int z1)
        {
            if(!hasUpper) throw new LayoutError("请在下层设置挑空，先复制一层到楼上。");
            var r=new Room{x0=Math.Min(x0,x1),z0=Math.Min(z0,z1),x1=Math.Max(x0,x1),z1=Math.Max(z0,z1)};
            if(r.x1-r.x0<200 || r.z1-r.z0<200 ||
               !Floors.Any(t=>r.x0<t.x1 && t.x0<r.x1 && t.z0<r.z1 && r.z0<t.z1))
                throw new LayoutError("请在房间里拖出至少 20 厘米的挑空范围。");
            var p=Copy();r.id=p.nextId++;p.voids.Add(r);return p;
        }
        public Layout FillVoid(int key)
        {
            var p=Copy();
            if(p.voids.RemoveAll(r=>r.id==key)!=1) throw new LayoutError("挑空已改变。");
            return p;
        }
        public Layout LinkFloor(Layout lower)
        {
            var p=Copy();p.floorGaps=lower.CeilingGaps().ToList();
            if(p.rooms.Count>0 && !Block.Build(p).Any(b=>b.kind==Part.Floor))
                throw new LayoutError("洞口会挖掉整个上层地板，请缩小范围。");
            return p;
        }
        public Layout Stack(out Layout above)
        {
            if(hasUpper || rooms.Count==0) throw new LayoutError("请选有房间的顶层。");
            var p=Copy();
            p.hasUpper=true;
            p.fixtures.RemoveAll(f=>f.kind==FixtureKind.Roof);
            for(int i=0;i<p.fixtures.Count;i++)
            {
                var f=p.fixtures[i];
                if(Linked(f))
                { p.CheckFootprint(f);f.height=StoreyRise;p.fixtures[i]=f; }
            }
            var top=Copy();
            top.voids.Clear();top.decor.Clear();
            var exterior=new HashSet<int>(walls.Where(w=>w.Exterior).Select(w=>w.id));
            var windows=new HashSet<int>(fixtures.Where(f=>f.kind==FixtureKind.Window).Select(f=>f.anchor));
            top.openings.RemoveAll(d=>exterior.Contains(d.wall) && !windows.Contains(d.id));
            top.cuts.RemoveAll(c=>c.wall && exterior.Contains(c.host) && c.bottom==0 && c.depth==0 &&
                !windows.Contains(c.id) && (c.shape==Aperture.Rectangle && c.top>=1800 ||
                fixtures.Any(f=>f.kind==FixtureKind.Door && f.anchor==c.id)));
            top.PruneFixtures();
            // Ground plinths copied to the next level would seal the stair opening.
            foreach(var b in top.solids.Where(b=>b.y1<=0).ToArray()) top=top.RemoveSolid(b.source);
            top.fixtures.RemoveAll(f=>f.kind==FixtureKind.Stairs ||
                (f.kind==FixtureKind.Beam || f.kind==FixtureKind.Column) && f.elevation+f.height<=0);
            top.FollowRoofs();
            above=top.LinkFloor(p);
            return p;
        }
    }
}
