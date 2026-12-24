using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace NaRoom
{
    // An orthogonal roof is the lower envelope of the distances to all exposed
    // segments. Past an endpoint the distance is max(normal, tangent). This is
    // the part which creates a valley instead of crossing two complete hips.
    internal sealed class RoofNet
    {
        internal sealed class Island
        {
            public List<Room> bays=new List<Room>();
            public int eave;
        }
        internal static List<Island> Islands(List<Room> bays,int eave)
        {
            var work=new List<Room>(bays);
            var result=new List<Island>();
            int Gap(Room a,Room b,bool x)=>Math.Max(a.Low(x),b.Low(x))-Math.Min(a.High(x),b.High(x));
            while(work.Count>0)
            {
                var island=new Island{eave=eave};
                island.bays.Add(work[0]);work.RemoveAt(0);
                for(int i=0;i<island.bays.Count;i++)
                {
                    var a=island.bays[i];
                    for(int j=work.Count-1;j>=0;j--)
                    {
                        var b=work[j];int u=Gap(a,b,true),v=Gap(a,b,false);
                        if(Math.Max(u,v)>0 || Math.Min(u,v)>=0) continue;
                        island.bays.Add(b);work.RemoveAt(j);
                    }
                }
                // Keep a gap between opposite eaves across a small court or alley.
                foreach(var a in island.bays)
                foreach(var b in bays)
                {
                    int u=Gap(a,b,true),v=Gap(a,b,false);
                    if(Math.Max(u,v)<=0 || Math.Max(u,v)>2*island.eave+100) continue;
                    int x=(Math.Max(a.x0,b.x0)+Math.Min(a.x1,b.x1))/2;
                    int z=(Math.Max(a.z0,b.z0)+Math.Min(a.z1,b.z1))/2;
                    if(bays.Any(r=>r.x0<x && r.x1>x && r.z0<z && r.z1>z)) continue;
                    island.eave=Math.Min(island.eave,Math.Max(Layout.Half,(Math.Max(u,v)-90)/2));
                }
                result.Add(island);
            }
            return result;
        }

        internal readonly struct Plane2 : IEquatable<Plane2>
        {
            internal readonly int axis,sign;
            internal readonly float line;
            internal Plane2(int axis,int sign,float line){this.axis=axis;this.sign=sign;this.line=line;}
            internal float D(Vector2 p)=>sign*(p[axis]-line);
            internal Vector2 Inward=>axis==0?new Vector2(sign,0):new Vector2(0,sign);
            public bool Equals(Plane2 q)=>axis==q.axis && sign==q.sign && line==q.line;
            public override bool Equals(object obj)=>obj is Plane2 q && Equals(q);
            public override int GetHashCode()=>line.GetHashCode()^(axis*13+sign);
        }
        internal sealed class Edge
        {
            internal Plane2 face;
            internal float a,b,cut=-1;
            internal bool startTip,endTip;
            internal float Width=>b-a;
            internal Vector2 At(float t,float depth=0)
            {
                var v=new Vector2();
                v[face.axis]=face.line+depth*face.sign;
                v[1-face.axis]=Mathf.Lerp(a,b,t);return v;
            }
        }
        internal sealed class Panel
        {
            internal Plane2 face;
            internal List<Vector2> v;
            internal Vector2 Center
            {
                get {var sum=Vector2.zero;foreach(var p in v) sum+=p;return sum/v.Count;}
            }
        }
        internal readonly List<Edge> outline=new List<Edge>();
        internal readonly List<Panel> panels=new List<Panel>();
        internal readonly List<Rect> floor=new List<Rect>();
        internal readonly List<(Vector2 a,Vector2 b,Plane2 face,bool valley,bool ridge)> seams=
            new List<(Vector2,Vector2,Plane2,bool,bool)>();
        internal readonly List<Vector2> tips=new List<Vector2>();
        internal readonly Vector2 scale,origin;
        internal readonly float lengthX,lengthZ;
        internal float height;
        const float Eps=.00002f;
        internal Vector2 World(Vector2 p)=>origin+new Vector2(p.x/scale.x,p.y/scale.y);
        internal Vector2 Direction(Vector2 p)=>new Vector2(p.x/scale.x,p.y/scale.y);
        static float Snap(float a)=>Mathf.Round(a*1000)*.001f;

        internal RoofNet(Island group,Fixture roof,bool fine)
        {
            bool flat=roof.style<2;
            bool gables=roof.style==2 || roof.style==3 && roof.craft==Craft.Kyoto;
            float bias=flat || roof.style==4?1:1.135f;
            scale=roof.RidgeAlongZ?new Vector2(1,bias):new Vector2(bias,1);
            int x0=group.bays.Min(b=>b.x0)-group.eave,z0=group.bays.Min(b=>b.z0)-group.eave;
            origin=new Vector2(x0,z0)*.001f;
            var rects=group.bays.Select(r=>Rect.MinMaxRect(
                Snap((r.x0-x0-group.eave)*.001f*scale.x),Snap((r.z0-z0-group.eave)*.001f*scale.y),
                Snap((r.x1-x0+group.eave)*.001f*scale.x),Snap((r.z1-z0+group.eave)*.001f*scale.y))).ToArray();
            lengthX=rects.Max(r=>r.xMax);lengthZ=rects.Max(r=>r.yMax);
            float[] Lines(int dim)=>rects.SelectMany(r=>new[]{r.min[dim],r.max[dim]})
                .Distinct().OrderBy(v=>v).ToArray();
            var xs=Lines(0);var zs=Lines(1);
            bool In(Vector2 p)=>rects.Any(r=>r.Contains(p));
            var edges=new List<Edge>();
            void Add(Plane2 q,float a,float b)
            {
                var last=edges.Find(e=>e.face.Equals(q) && Mathf.Abs(e.b-a)<Eps);
                if(last!=null) last.b=b;
                else edges.Add(new Edge{face=q,a=a,b=b});
            }
            for(int i=1;i<xs.Length;i++)
            for(int j=1;j<zs.Length;j++)
            {
                float l=xs[i-1],r=xs[i],b=zs[j-1],t=zs[j];
                var cell=Rect.MinMaxRect(l,b,r,t);
                if(!In(cell.center)) continue;
                floor.Add(cell);
                if(i==1 || !In(new Vector2((xs[i-2]+l)/2,cell.center.y))) Add(new Plane2(0,1,l),b,t);
                if(i==xs.Length-1 || !In(new Vector2((xs[i+1]+r)/2,cell.center.y))) Add(new Plane2(0,-1,r),b,t);
                if(j==1 || !In(new Vector2(cell.center.x,(zs[j-2]+b)/2))) Add(new Plane2(1,1,b),l,r);
                if(j==zs.Length-1 || !In(new Vector2(cell.center.x,(zs[j+1]+t)/2))) Add(new Plane2(1,-1,t),l,r);
            }
            outline.AddRange(edges);
            // Terminal walls may carry an upper gable. Its two neighbouring
            // slopes must reach the apex before the next re-entrant corner.
            var used=new HashSet<Vector2Int>();
            foreach(var e in edges.OrderBy(s=>s.Width))
            {
                Edge Meet(int k)=>edges.Find(s=>s.face.axis!=e.face.axis && s.face.sign==(k==0?1:-1) &&
                    Mathf.Abs(s.face.line-(k==0?e.a:e.b))<Eps &&
                    Mathf.Abs((e.face.sign>0?s.a:s.b)-e.face.line)<Eps);
                var a=Meet(0);var b=Meet(1);
                e.startTip=a!=null;e.endTip=b!=null;
                if(a!=null) tips.Add(e.At(0));
                if(b!=null) tips.Add(e.At(1));
                if(!gables || a==null || b==null || Mathf.Min(a.Width,b.Width)<e.Width*.501f) continue;
                var k0=Key(e.At(0));var k1=Key(e.At(1));
                if(used.Contains(k0) || used.Contains(k1)) continue;
                used.Add(k0);used.Add(k1);
                e.cut=roof.style==2?0:Snap(e.Width*.237f);
            }
            if(flat) return;
            var x=xs.ToList();var z=zs.ToList();
            foreach(var e in outline)
                if(e.cut>0) (e.face.axis==0?x:z).Add(Snap(e.face.line+e.cut*e.face.sign));
            float[] Sorted(List<float> values)=>values.Distinct().OrderBy(q=>q).ToArray();
            xs=Sorted(x);zs=Sorted(z);
            for(int i=1;i<xs.Length;i++)
            for(int j=1;j<zs.Length;j++)
            {
                var cell=Rect.MinMaxRect(xs[i-1],zs[j-1],xs[i],zs[j]);
                if(In(cell.center)) Solve(cell);
            }
            height=panels.Max(p=>p.v.Max(v=>p.face.D(v)));
            if(height<Eps) throw new LayoutError("屋顶覆盖范围太小，请调整出檐。");
            var curved=roof.craft==Craft.Jiangnan || roof.craft==Craft.Kyoto;
            if(curved) Courses(fine?7:3);
            Connect(curved && fine);
        }

        static List<Vector2> Corners(Rect r)=>new List<Vector2>{r.min,new Vector2(r.xMax,r.yMin),
            r.max,new Vector2(r.xMin,r.yMax)};
        static void Split(List<Vector2> poly,Func<Vector2,float> distance,out List<Vector2> low,out List<Vector2> high)
        {
            low=null;high=null;
            if(poly==null || poly.Count<3)return;
            float min=float.MaxValue,max=float.MinValue;
            foreach(var v in poly){float f=distance(v);min=Mathf.Min(min,f);max=Mathf.Max(max,f);}
            if(max<=Eps) {low=poly;return;}
            if(min>=-Eps) {high=poly;return;}
            low=new List<Vector2>();high=new List<Vector2>();
            Vector2 prev=poly[poly.Count-1];float a=distance(prev);
            foreach(var p in poly)
            {
                float b=distance(p);
                if(a>Eps && b< -Eps || a< -Eps && b>Eps)
                {
                    var at=Vector2.Lerp(prev,p,a/(a-b));
                    low.Add(at);high.Add(at);
                }
                if(b<=Eps) low.Add(p);
                if(b>=-Eps) high.Add(p);
                prev=p;a=b;
            }
            if(low.Count<3) low=null;
            if(high.Count<3) high=null;
        }
        void Solve(Rect box)
        {
            var center=box.center;
            var direct=new Dictionary<(int,int),Plane2>();
            var corners=new List<(Plane2 a,Plane2 b)>();
            foreach(var edge in outline)
            {
                Plane2 plane=edge.face;
                if(plane.D(center)<=0)continue;
                float u=center[1-plane.axis];
                if(u<edge.a || u>edge.b)
                {
                    corners.Add((plane,new Plane2(1-plane.axis,u<edge.a?-1:1,u<edge.a?edge.a:edge.b)));
                    continue;
                }
                if(edge.cut>=0 && plane.D(center)>=edge.cut) continue;
                var key=(plane.axis,plane.sign);
                if(!direct.TryGetValue(key,out var old) || plane.D(center)<old.D(center)) direct[key]=plane;
            }
            var group=new List<Panel>();
            foreach(var a in direct.Values)
            {
                var p=Corners(box);
                foreach(var b in direct.Values)
                {
                    if(a.Equals(b)) continue;
                    Split(p,v=>a.D(v)-b.D(v),out p,out _);
                    if(p==null)break;
                }
                if(p!=null) group.Add(new Panel{v=p,face=a});
            }
            foreach(var cut in corners)
            {
                var next=new List<Panel>();
                void Keep(List<Vector2> p,Plane2 d){if(p!=null)next.Add(new Panel{v=p,face=d});}
                foreach(var panel in group)
                {
                    Plane2 d=panel.face,a=cut.a,b=cut.b;
                    if(panel.v.All(v=>d.D(v)<=a.D(v)+Eps) || panel.v.All(v=>d.D(v)<=b.D(v)+Eps))
                    {next.Add(panel);continue;}
                    Split(panel.v,v=>d.D(v)-a.D(v),out var old,out var test);
                    Keep(old,d);
                    Split(test,v=>d.D(v)-b.D(v),out old,out test);
                    Keep(old,d);
                    Split(test,v=>a.D(v)-b.D(v),out var l,out var h);
                    Keep(l,b);Keep(h,a);
                }
                group=next;
            }
            panels.AddRange(group);
        }
        void Courses(int bands)
        {
            var old=panels.ToArray();panels.Clear();
            foreach(var panel in old)
            {
                var remaining=panel.v;var face=panel.face;
                for(int k=1;k<bands && remaining!=null;k++)
                {
                    float h=Mathf.Round(height*k/bands*2000)*.0005f;
                    Split(remaining,p=>face.D(p)-h,out var bottom,out remaining);
                    if(bottom!=null) panels.Add(new Panel{face=face,v=bottom});
                }
                if(remaining!=null) panels.Add(new Panel{face=face,v=remaining});
            }
        }

        // Register both halves of every split edge in the same integer line
        // coordinates. This removes T-junctions before bending the surface.
        static Vector2Int Key(Vector2 p)=>Vector2Int.RoundToInt(p*2000);
        static Vector2 V(Vector2Int k)=>(Vector2)k*.0005f;
        static (int,int) Line(Vector2Int a,Vector2Int b)
        {
            if(a.x==b.x)return (0,a.x);
            if(a.y==b.y)return (1,a.y);
            return (a.x>b.x)==(a.y>b.y)?(2,a.x-a.y):(3,a.x+a.y);
        }
        internal int breaks,uncovered;
        void Connect(bool fine)
        {
            var knots=new Dictionary<(int,int),HashSet<Vector2Int>>();
            var routes=new Dictionary<(Vector2Int,Vector2Int),Panel>();
            foreach(var panel in panels)
            {
                var v=panel.v.Select(Key).Distinct().ToArray();
                panel.v=v.Select(V).ToList();
                for(int i=0;i<v.Length;i++)
                {
                    var a=v[i];var b=v[(i+1)%v.Length];var line=Line(a,b);
                    if(!knots.TryGetValue(line,out var pts)) knots.Add(line,pts=new HashSet<Vector2Int>());
                    pts.Add(a);pts.Add(b);
                }
            }
            panels.RemoveAll(p=>p.v.Count<3);
            foreach(var panel in panels)
            {
                var v=panel.v.Select(Key).ToArray();
                var path=new List<Vector2>();
                for(int i=0;i<v.Length;i++)
                {
                    var a=v[i];var b=v[(i+1)%v.Length];
                    int axis=a.x==b.x?1:0;
                    int sign=b[axis]>a[axis]?1:-1;
                    var prev=a;
                    foreach(var end in knots[Line(a,b)].Where(p=>(p[axis]-a[axis])*sign>0 &&
                        (p[axis]-b[axis])*sign<=0).OrderBy(p=>p[axis]*sign))
                    {
                        if(routes.TryGetValue((end,prev),out var adj))
                        {
                            routes.Remove((end,prev));
                            var u=V(prev);var w=V(end);
                            var left=panel.face;var right=adj.face;
                            if(!left.Equals(right) && Mathf.Abs(left.D(u)-right.D(u))<.00065f &&
                                Mathf.Abs(left.D(w)-right.D(w))<.00065f)
                            {
                                bool valley=left.D(panel.Center)>right.D(panel.Center);
                                seams.Add((u,w,left,valley,left.axis==right.axis));
                            }
                            else if(!left.Equals(right))
                            {
                                bool Gable(Edge e,Vector2 p)=>e.cut>0 && Mathf.Abs(e.face.D(p)-e.cut)<.00065f &&
                                    p[1-e.face.axis]>=e.a+e.cut-.00065f && p[1-e.face.axis]<=e.b-e.cut+.00065f;
                                if(!outline.Any(e=>Gable(e,u) && Gable(e,w))) uncovered++;
                            }
                        }
                        else routes.Add((prev,end),panel);
                        var s=V(prev);var t=V(end);
                        int n=fine?Mathf.Clamp(Mathf.CeilToInt(Vector2.Distance(s,t)/.66f),1,25):1;
                        for(int k=0;k<n;k++)path.Add(Vector2.Lerp(s,t,(float)k/n));
                        prev=end;
                    }
                }
                panel.v=path;
            }
            foreach(var key in routes.Keys)
            {
                var p=(V(key.Item1)+V(key.Item2))*.5f;
                if(!outline.Any(e=>Mathf.Abs(e.face.D(p))<.00065f &&
                    p[1-e.face.axis]>=e.a-.0006f && p[1-e.face.axis]<=e.b+.0006f)) breaks++;
            }
        }
    }
}
