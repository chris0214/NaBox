using System;
using System.Collections.Generic;
using System.Linq;

namespace NaRoom
{
    public sealed partial class Layout
    {
        public bool UsesRoofContour(Fixture roof)=>roof.roofScope!=0 &&
            rooms.Exists(r=>roof.roofScope<0 || roof.roofScope==r.id) &&
            (HasShapes || roof.roofScope>0 && walls.Any(w=>w.Shared &&
                (w.minus==roof.roofScope || w.plus==roof.roofScope) &&
                fixtures.Exists(k=>k.kind==FixtureKind.Roof && k.elevation==roof.elevation &&
                    k.roofScope==(w.minus==roof.roofScope?w.plus:w.minus))));

        // Touching corners or overlapping bounds are not a roof junction.
        // Only follow shared walls, and keep an independently placed cover free.
        public List<Fixture> RoofGroup(Fixture roof)
        {
            var group=new List<Fixture>{roof};
            if(roof.roofScope<=0)return group;
            var visited=new HashSet<int>{roof.roofScope};
            for(int i=0;i<group.Count;i++)
            {
                int room=group[i].roofScope;
                foreach(var w in walls)
                {
                    if(!w.Shared || w.minus!=room && w.plus!=room)continue;
                    int next=w.minus==room?w.plus:w.minus;
                    if(!visited.Add(next))continue;
                    var other=fixtures.Find(k=>k.kind==FixtureKind.Roof && k.roofScope==next &&
                        k.elevation==roof.elevation && k.id!=roof.id);
                    if(other.id!=0)group.Add(other);
                }
            }
            group.Sort((a,b)=>a.id.CompareTo(b.id));
            return group;
        }

        public List<PlanPoint[]> RoofContours(Fixture roof,double eave)=>
            RoofContours(roof,eave,RoofGroup(roof),out _);

        // A corner on a shared wall has exactly one position. Compute it
        // once on the outside of the connected rooms, then cut each room
        // back out along the same joints. This includes courtyard returns.
        public List<PlanPoint[]> RoofContours(Fixture roof,double eave,List<Fixture> group,out List<bool[]> joins)
        {
            int scope=roof.roofScope;
            var skin=group.ToDictionary(t=>t.roofScope,t=>eave<=0?0:t.id==roof.id?eave:t.overhang+Half);
            var outer=new Dictionary<(int x,int z),PlanPoint>();
            if(group.Count>1 && eave>0)
            {
                foreach(var loop in WalkRings(skin.ContainsKey))
                {
                    var shifted=EaveLoop(loop.path,loop.walls.Select(w=>w.Shared?0:
                        skin[w.minus!=0?w.minus:w.plus]).ToList());
                    for(int i=0;i<shifted.Length;i++)
                        outer[(loop.path[i].X,loop.path[i].Z)]=shifted[i];
                }
            }
            var result=new List<PlanPoint[]>();
            joins=new List<bool[]>();
            foreach(var loop in WalkRings(id=>id!=0 && (scope<0 || scope==id)))
            {
                var path=loop.path;
                result.Add(outer.Count>0?path.Select(p=>outer.TryGetValue((p.X,p.Z),out var v)?v:p).ToArray():
                    EaveLoop(path,loop.walls.Select(w=>w.Shared?0:eave).ToList()));
                joins.Add(loop.walls.Select(w=>w.Shared && skin.ContainsKey(w.minus) && skin.ContainsKey(w.plus)).ToArray());
            }
            return result;
        }

        // Walk the exposed half-edges, keeping the covered area on the left.
        IEnumerable<(List<PlanPoint> path,List<Wall> walls)> WalkRings(Func<int,bool> Covered)
        {
            var edges=new List<(int a,int b,Wall wall,bool flip)>();
            foreach(var w in walls)
            {
                bool minus=Covered(w.minus),plus=Covered(w.plus);
                if(minus==plus)continue;
                bool flip=!(w.vertical?minus:plus);
                edges.Add((flip?w.end:w.start,flip?w.start:w.end,w,flip));
            }
            while(edges.Count!=0)
            {
                var path=new List<PlanPoint>();var sides=new List<Wall>();
                var current=edges[0];int first=current.a;
                for(;;)
                {
                    edges.Remove(current);
                    var w=current.wall;
                    foreach(var q in w.Samples(current.flip).Take(w.Steps))
                    {
                        path.Add(q);
                        sides.Add(w);
                    }
                    if(current.b==first)break;
                    var candidates=edges.Where(k=>k.a==current.b).ToList();
                    if(candidates.Count==0)throw new LayoutError("这段外墙还没有合拢，请先连接两个墙角。");
                    var from=w.Away(current.b);
                    double Turn(PlanPoint d)
                    {
                        double angle=Math.Atan2(d.Cross(from),from.Dot(d));
                        return angle<=0?angle+2*Math.PI:angle;
                    }
                    current=candidates.OrderBy(k=>Turn(k.wall.Away(k.a))).First();
                }
                if(path.Count<3)continue;
                yield return (path,sides);
            }
        }

        static PlanPoint[] EaveLoop(List<PlanPoint> path,List<double> offsets)
        {
            int count=path.Count;
            var shifted=new PlanPoint[count];
            // Narrow recesses can fold a long overhang back through itself.
            // Reduce just the protruding lip on this loop until it stays simple.
            for(int attempt=0;attempt<10;attempt++)
            {
                double Reach(int i)=>offsets[i]<=Half?offsets[i]:
                    Half+(offsets[i]-Half)*(attempt==9?0:Math.Pow(.64,attempt));
                for(int i=0;i<count;i++)
                {
                    int prev=(i+count-1)%count;
                    var a=(path[i]-path[prev]).Unit;var b=(path[(i+1)%count]-path[i]).Unit;
                    var u=a.Left*(-Reach(prev));var v=b.Left*(-Reach(i));
                    double cross=a.Cross(b);
                    var delta=Math.Abs(cross)<1e-6?(u+v)*.5:u+a*((v-u).Cross(b)/cross);
                    double cap=Math.Max(Reach(i),Reach(prev))*3;
                    shifted[i]=path[i]+(delta.Length>cap?delta.Unit*cap:delta);
                }
                bool valid=true;
                for(int i=0;i<count && valid;i++)
                {
                    int n=(i+1)%count;
                    var segment=shifted[n]-shifted[i];
                    if(segment.Dot(path[n]-path[i])<=0){valid=false;break;}
                    for(int j=i+2;j<count;j++)
                    {
                        int k=(j+1)%count;
                        if(k==i)continue;
                        var other=shifted[k]-shifted[j];double d=segment.Cross(other);
                        if(Math.Abs(d)<1e-8)continue;
                        var offset=shifted[j]-shifted[i];
                        double t=offset.Cross(other)/d,u=offset.Cross(segment)/d;
                        if(t>=0 && t<=1 && u>=0 && u<=1){valid=false;break;}
                    }
                }
                if(valid)return shifted;
            }
            // Align to the wall envelope when overhangs cannot clear the notch.
            return shifted;
        }
    }
}
