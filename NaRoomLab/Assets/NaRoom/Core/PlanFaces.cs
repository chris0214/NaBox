using System;
using System.Collections.Generic;
using System.Linq;

namespace NaRoom
{
    public sealed partial class Layout
    {
        // Intersect analytic carriers, then limit both stations to the actual wall.
        // Endpoints are considered separately so a rounded millimetre also snaps.
        static IEnumerable<PlanPoint> Intersections(Wall a,Wall b)
        {
            yield return a.P;yield return a.Q;yield return b.P;yield return b.Q;
            foreach(var at in CarrierCrossings(a,b))yield return at;
        }

        static IEnumerable<PlanPoint> CarrierCrossings(Wall a,Wall b)
        {
            if(a.bow!=0 && b.bow==0){var swap=b;b=a;a=swap;}
            if(b.bow==0)
            {
                var d=a.Q-a.P;var e=b.Q-b.P;double cross=d.Cross(e);
                if(Math.Abs(cross)>.001)yield return a.P+d*((b.P-a.P).Cross(e)/cross);
                yield break;
            }
            PlanPoint foot,along;
            if(a.bow==0)
            {
                along=(a.Q-a.P).Unit;
                foot=a.P+along*(b.Centre-a.P).Dot(along);
            }
            else
            {
                var d=a.Centre-b.Centre;
                if(d.Length<.001)yield break;
                foot=b.Centre+d*((d.Dot(d)+b.Radius*b.Radius-a.Radius*a.Radius)/(2*d.Dot(d)));
                along=d.Unit.Left;
            }
            var delta=foot-b.Centre;
            double h=b.Radius*b.Radius-delta.Dot(delta);
            if(h<0)yield break;
            yield return foot+along*Math.Sqrt(h);
            yield return foot-along*Math.Sqrt(h);
        }

        static bool SamePath(Wall w,Wall s)=>((w.P-s.P).Length<1 && (w.Q-s.Q).Length<1 ||
            (w.P-s.Q).Length<1 && (w.Q-s.P).Length<1) && (w.At(.5)-s.At(.5)).Length<1;

        // Round once for both hosts. Independently projecting a grid end onto
        // the circle can round back to a different millimetre and open a gap.
        static void AddStation(SortedDictionary<double,PlanPoint> stations,double t,Wall w,PlanPoint joint)
        {
            if(stations.Keys.All(v=>Math.Abs(v-t)*w.Length>1.5))stations.Add(t,joint);
        }
        Layout Arrange(List<Wall> input,bool inserting)
        {
            var p=Copy();
            var marks=input.Select(w=>new SortedDictionary<double,PlanPoint>{{0,w.P},{1,w.Q}}).ToArray();
            for(int i=0;i<input.Count;i++)
            for(int j=0;j<i;j++)
            {
                var u=input[i];var v=input[j];
                foreach(var point in Intersections(u,v))
                {
                    if(u.Distance(point)>.85 || v.Distance(point)>.85)continue;
                    double a=u.Project(point),b=v.Project(point);
                    if(!inserting && Math.Min(a,1-a)*u.Length>1.5 && Math.Min(b,1-b)*v.Length>1.5)
                        throw new LayoutError("碰到另一面墙了，请往回拖一点。");
                    var joint=point.Grid;
                    AddStation(marks[i],a,u,joint);AddStation(marks[j],b,v,joint);
                }
            }

            p.walls.Clear();p.corners.Clear();
            var keys=new Dictionary<(int,int),int>();
            int Vertex(PlanPoint at)
            {
                if(keys.TryGetValue((at.X,at.Z),out int key))return key;
                var c=corners.Find(s=>s.x==at.X && s.z==at.Z);
                if(c.id==0)c=new Corner{id=p.nextId++,x=at.X,z=at.Z};
                keys.Add((at.X,at.Z),c.id);
                p.corners.Add(c);return c.id;
            }
            for(int i=0;i<input.Count;i++)
            {
                var splits=marks[i].ToArray();
                for(int j=1;j<splits.Length;j++)
                {
                    var start=splits[j-1];var end=splits[j];
                    var w=splits.Length==2?input[i]:input[i].Portion(start.Key,end.Key,false,start.Value,end.Value);
                    if(p.walls.Any(s=>SamePath(w,s)))continue;
                    if(w.id==0 || j>1)w.id=p.nextId++;
                    w.start=Vertex(w.P);w.end=Vertex(w.Q);
                    p.walls.Add(w);
                }
            }
            // Snapping to a nearby node is explicit. Do not leave invisible slits.
            foreach(var w in p.walls)
            foreach(var c in p.corners)
                if(c.id!=w.start && c.id!=w.end && w.Distance(new PlanPoint(c.x,c.z))<Thickness-.5)
                    throw new LayoutError("端点离墙太近，请吸附到墙上，或拉开至少 16 厘米。");

            p.TraceFaces(this);
            if(!inserting && p.rooms.Count!=rooms.Count)
                throw new LayoutError("这里会把房间挤掉或切开，请往回拖一点。");

            var hosts=walls.Select(old=>input.Any(w=>w.id==old.id)?input.First(w=>w.id==old.id):old).ToList();
            p.TransferPortals(this,hosts);
            p.FollowFinishes(hosts);
            p.ResumeTrim();
            // A straightened final arc returns to the original orthogonal solver.
            if(!p.HasShapes)return p.Rebuild();
            p.FollowRoofs();
            return p;
        }

        sealed class FloorFace
        {
            public List<int> directions;
            public Room room;
            public Dictionary<int,int> scores=new Dictionary<int,int>();
        }
        // Two directed half-edges per wall. Turning clockwise from the returning
        // tangent walks the face on the left, even at a T on an arc.
        void TraceFaces(Layout source)
        {
            var fan=corners.ToDictionary(c=>c.id,c=>new List<int>());
            Wall Edge(int d)=>walls[d/2];
            int Start(int d)=>(d&1)==0?Edge(d).start:Edge(d).end;
            double Angle(int d)
            {
                var v=Edge(d).Away(Start(d));
                return Math.Atan2(v.z,v.x);
            }
            for(int d=0;d<walls.Count*2;d++)fan[Start(d)].Add(d);
            foreach(var list in fan.Values)
            {
                list.Sort((a,b)=>Angle(a).CompareTo(Angle(b)));
                for(int i=0;list.Count>1 && i<list.Count;i++)
                {
                    double turn=Angle(list[(i+1)%list.Count])-Angle(list[i]);
                    if(i==list.Count-1)turn+=Math.PI*2;
                    if(turn<.12)throw new LayoutError("两面墙几乎叠在一起了，请把夹角拉大一点。");
                }
            }
            var seen=new HashSet<int>();
            var faces=new List<FloorFace>();
            for(int d=0;d<walls.Count*2;d++)
            {
                if(seen.Contains(d))continue;
                var walk=new List<int>();int next=d;
                while(seen.Add(next))
                {
                    walk.Add(next);
                    var choices=fan[Start(next^1)];
                    next=choices[(choices.IndexOf(next^1)+choices.Count-1)%choices.Count];
                }
                var used=new HashSet<int>(walk);
                walk.RemoveAll(k=>used.Contains(k^1)); // an unfinished partition is not a floor boundary
                var ring=new List<PlanPoint>();
                var face=new FloorFace{directions=walk};
                double area=0;
                foreach(int k in walk)
                {
                    var w=Edge(k);bool reverse=(k&1)!=0;
                    double segment=w.bow==0?0:w.Radius*w.Radius*(w.Sweep-Math.Sin(w.Sweep));
                    area+=(reverse?-.5:.5)*(w.P.Cross(w.Q)+segment);
                    ring.AddRange(w.Samples(reverse).Take(w.Steps));
                    var before=source.walls.Find(s=>s.id==w.id);
                    int id=(before.id==0?w.vertical:before.vertical)!=reverse?w.minus:w.plus;
                    if(id!=0)face.scores[id]=(face.scores.TryGetValue(id,out int score)?score:0)+w.Length;
                }
                if(area<.5)continue;
                if(area<MinRoom*MinRoom*.5 || ring.Count<3)throw new LayoutError("房间太小，请把墙再拉开一些。");
                face.room=new Room{x0=ring.Min(v=>v.X),z0=ring.Min(v=>v.Z),x1=ring.Max(v=>v.X),z1=ring.Max(v=>v.Z),
                    enclosedArea=(long)Math.Round(area),contour=ring.SelectMany(v=>new[]{v.X,v.Z}).ToArray()};
                faces.Add(face);
            }
            rooms.Clear();tiles.Clear();
            for(int i=0;i<walls.Count;i++)
            {
                var w=walls[i];w.minus=w.plus=0;walls[i]=w;
            }
            var assigned=new HashSet<int>();
            foreach(var f in faces.OrderByDescending(f=>f.scores.Values.DefaultIfEmpty(0).Max()))
            {
                int id=f.scores.OrderByDescending(v=>v.Value).Select(v=>v.Key).FirstOrDefault(v=>!assigned.Contains(v));
                if(id==0)
                {
                    // A temporarily open room may close again after moving a wall.
                    var candidate=f.room;
                    id=source.openRooms.Where(r=>!assigned.Contains(r.id) && r.x0==candidate.x0 && r.x1==candidate.x1 &&
                        r.z0==candidate.z0 && r.z1==candidate.z1).Select(r=>r.id).FirstOrDefault();
                }
                if(id==0)id=nextId++;
                assigned.Add(id);
                f.room.id=id;rooms.Add(f.room);
                foreach(int k in f.directions)
                {
                    var w=Edge(k);
                    if(w.vertical!=((k&1)!=0))w.minus=id;else w.plus=id;
                    walls[k/2]=w;
                }
            }
            foreach(var face in faces)
            foreach(var other in faces)
            {
                if(face==other)continue;
                var v=Edge(other.directions[0]).At(.5);
                if(!other.directions.Any(k=>face.directions.Contains(k^1)) && face.room.ContainsPoint(v.X,v.Z))
                    throw new LayoutError("房间套在另一间里面了，请从现有墙上开始画隔断。");
            }
            openRooms.RemoveAll(r=>assigned.Contains(r.id));
            if(rooms.Count<source.rooms.Count)
            {
                foreach(var old in source.rooms.Where(r=>!assigned.Contains(r.id)))
                {
                    var cell=source.Interior(old);
                    if(!rooms.Any(r=>r.ContainsPoint((cell.x0+cell.x1)/2,(cell.z0+cell.z1)/2)))
                        openRooms.Add(old);
                }
            }
            rooms.Sort((a,b)=>a.id.CompareTo(b.id));
        }
    }
}
