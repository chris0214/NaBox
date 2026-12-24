using System;
using System.Collections.Generic;
using System.Linq;

namespace NaRoom
{
    // Coordinates are mm, kept in double until a node or a mesh is emitted.
    public readonly struct PlanPoint
    {
        public readonly double x,z;
        public PlanPoint(double x,double z){this.x=x;this.z=z;}
        public int X=>(int)Math.Round(x);
        public int Z=>(int)Math.Round(z);
        public PlanPoint Grid=>new PlanPoint(X,Z);
        public double Length=>Math.Sqrt(x*x+z*z);
        public PlanPoint Unit=>this/Math.Max(1e-12,Length);
        public PlanPoint Left=>new PlanPoint(-z,x);
        public double Dot(PlanPoint v)=>x*v.x+z*v.z;
        public double Cross(PlanPoint v)=>x*v.z-z*v.x;
        public PlanPoint Rotate(double t)=>this*Math.Cos(t)+Left*Math.Sin(t);
        public static PlanPoint operator +(PlanPoint a,PlanPoint b)=>new PlanPoint(a.x+b.x,a.z+b.z);
        public static PlanPoint operator -(PlanPoint a,PlanPoint b)=>new PlanPoint(a.x-b.x,a.z-b.z);
        public static PlanPoint operator *(PlanPoint a,double k)=>new PlanPoint(a.x*k,a.z*k);
        public static PlanPoint operator /(PlanPoint a,double k)=>a*(1/k);
    }

    public partial struct Wall
    {
        public PlanPoint P=>free?new PlanPoint(ax,az):new PlanPoint(vertical?line:a,vertical?a:line);
        public PlanPoint Q=>free?new PlanPoint(bx,bz):new PlanPoint(vertical?line:b,vertical?b:line);
        public PlanPoint NormalDir=>vertical?new PlanPoint(1,0):(Q-P).Unit.Left;
        public double Sweep=>-4*Math.Atan2(2*bow,(Q-P).Length);
        public double Radius=>bow==0?double.PositiveInfinity:Math.Abs((Q-P).Dot(Q-P)/(8*bow)+bow*.5);
        internal PlanPoint Centre=>(P+Q)*.5+(Q-P).Unit.Left*(bow*.5-(Q-P).Dot(Q-P)/(8*bow));
        // At most 5 degrees or 3 mm chord error for ordinary rooms.
        public int Steps=>bow==0?1:Math.Min(256,Math.Max(4,(int)Math.Ceiling(Math.Abs(Sweep)/
            Math.Min(Math.PI/36,2*Math.Acos(Math.Max(0,1-3/Radius))))));
        public PlanPoint At(double t)
        {
            if(t<=0)return P;
            if(t>=1)return Q;
            if(bow==0)return P+(Q-P)*t;
            var c=Centre;
            return c+(P-c).Rotate(Sweep*t);
        }
        public PlanPoint Direction(double t)=>(Q-P).Unit.Rotate((t-.5)*Sweep);
        public double Project(PlanPoint q)
        {
            if(bow==0)return Math.Max(0,Math.Min(1,(q-P).Dot(Q-P)/(Q-P).Dot(Q-P)));
            var m=At(.5)-Centre;
            var v=q-Centre;
            double t=.5+Math.Atan2(m.Cross(v),m.Dot(v))/Sweep;
            return t>0 && t<1?t:(q-P).Length<(q-Q).Length?0:1;
        }
        public double Distance(PlanPoint q)=>(q-At(Project(q))).Length;
        public PlanPoint Away(int vertex)=>vertex==start?Direction(0):Direction(1)*-1;
        public IEnumerable<PlanPoint> Samples(bool reverse=false)
        {
            int count=Steps;
            for(int i=0;i<=count;i++)yield return At((reverse?count-i:i)/(double)count);
        }
        internal static Wall Edge(PlanPoint p,PlanPoint q,double rise=0,Wall prior=default)
        {
            p=p.Grid;q=q.Grid;
            double length=(q-p).Length;
            if(Math.Max(Math.Max(Math.Abs(p.x),Math.Abs(p.z)),Math.Max(Math.Abs(q.x),Math.Abs(q.z)))>Layout.Limit ||
                length<1 || double.IsNaN(rise) || Math.Abs(rise)>length*.5+1)
                throw new LayoutError("两个墙角太近了，请拉远一点，或减小弧度。");
            if(Math.Abs(rise)<.001)rise=0;
            bool axial=rise==0 && (p.X==q.X || p.Z==q.Z);
            bool v=axial && p.X==q.X;
            bool flip=axial && (v?p.Z>q.Z:p.X>q.X);
            var w=new Wall{free=!axial,vertical=v,id=prior.id,minus=prior.minus,plus=prior.plus,
                breakStart=flip?prior.breakEnd:prior.breakStart,breakEnd=flip?prior.breakStart:prior.breakEnd};
            if(axial)
            {
                w.line=v?p.X:p.Z;w.a=v?Math.Min(p.Z,q.Z):Math.Min(p.X,q.X);
                w.b=v?Math.Max(p.Z,q.Z):Math.Max(p.X,q.X);
            }
            else
            {
                w.line=Layout.Limit*3; w.ax=p.X;w.az=p.Z;w.bx=q.X;w.bz=q.Z;w.bow=rise;
                w.b=(int)Math.Round(rise==0?length:Math.Abs(w.Sweep)*w.Radius);
                if(w.Radius<Layout.Thickness)throw new LayoutError("圆角太紧，请给墙体留出至少 16 厘米半径。");
            }
            if(w.Length<Layout.Thickness)throw new LayoutError("请对齐接点，或留出至少 16 厘米。");
            return w;
        }
        internal Wall Portion(double lo,double hi,bool mark,PlanPoint? startPoint=null,PlanPoint? endPoint=null)
        {
            double rise=bow==0?0:Math.Sign(bow)*Radius*(1-Math.Cos(Sweep*(hi-lo)/2));
            var w=Edge(startPoint??At(lo),endPoint??At(hi),rise,this);
            w.breakStart=lo==0?breakStart:mark;
            w.breakEnd=hi==1?breakEnd:mark;
            return w;
        }
    }

    public sealed partial class Layout
    {
        public bool HasShapes=>walls.Exists(w=>w.free);
        public Layout DrawSegment(int x,int z,int u,int v)
        {
            if(x==u || z==v)return x==u?Split(true,x,z,v):Split(false,z,x,u);
            return AddEdges(Wall.Edge(new PlanPoint(x,z),new PlanPoint(u,v)));
        }
        Layout AddEdges(params Wall[] edges)=>Arrange(walls.Concat(edges).ToList(),true);
        Layout Rectangle(int l,int b,int r,int t)
        {
            var a=new PlanPoint(l,b);var q=new PlanPoint(r,b);
            var c=new PlanPoint(r,t);var d=new PlanPoint(l,t);
            var p=AddEdges(Wall.Edge(a,q),Wall.Edge(q,c),Wall.Edge(c,d),Wall.Edge(d,a));
            CheckNewRoom(p,(long)(r-l)*(t-b));
            return p;
        }
        void CheckNewRoom(Layout p,long area)
        {
            if(p.rooms.Count!=rooms.Count+1 || Math.Abs(p.rooms.Sum(r=>r.Area)-rooms.Sum(r=>r.Area)-area)>10)
                throw new LayoutError("这里和已有房间重叠了。请贴着外墙画，或用「画墙」分隔。");
        }
        public Layout CircleRoom(int x,int z,int radius)
        {
            if(radius<MinRoom/2 || radius>Limit) throw new LayoutError("从圆心往外拖，直径至少 0.5 米。");
            var centre=new PlanPoint(x,z);
            var edges=new List<Wall>();
            for(int i=0;i<4;i++)
            {
                PlanPoint Border(int k)=>centre+new PlanPoint(radius,0).Rotate(Math.PI*k/2);
                edges.Add(Wall.Edge(Border(i),Border(i+1),-radius*(1-Math.Sqrt(.5))));
            }
            var p=AddEdges(edges.ToArray());
            CheckNewRoom(p,(long)Math.Round(Math.PI*radius*radius));
            return p;
        }

        public Layout Bend(int id,double rise)
        {
            var w=GetWall(id);
            if(Math.Abs(rise-w.bow)<.001)return this;
            return ChangeEdge(w,Wall.Edge(w.P,w.Q,rise,w));
        }
        Layout ChangeEdge(Wall old,Wall replacement)=>
            Arrange(walls.Select(w=>w.id==old.id?replacement:w).ToList(),false);

        public Layout MoveCorner(int key,int x,int z)
        {
            if(!corners.Exists(c=>c.id==key))throw new LayoutError("请重新选墙角。");
            if(walls.Count(w=>w.start==key || w.end==key)>2)
                throw new LayoutError("这里连着多面墙。直接拖墙身，只移动选中的这段。");
            return Relocate(new Dictionary<int,PlanPoint>{{key,new PlanPoint(x,z)}},default,default);
        }

        // A return can keep the original curved partition. Require a new closed
        // face so that a skew junction can never create a dangling divider.
        public Layout KeepPartition(Wall former)
        {
            if(!former.free)return Split(former.vertical,former.line,former.a,former.b);
            var result=AddEdges(Wall.Edge(former.P,former.Q,former.bow));
            if(result.rooms.Count!=rooms.Count+1)
                throw new LayoutError("原墙两端接不上，请先沿墙选出一段。");
            return result;
        }

        // An uncut divider at a T is free to slide along the through wall.
        // Follow its carrier, not a little return across the adjacent room.
        static bool ThroughPair(Wall a,Wall b,int key)
        {
            if(a.Away(key).Dot(b.Away(key))>-.99998)return false;
            if(a.bow==0 || b.bow==0)return a.bow==0 && b.bow==0;
            return (a.Centre-b.Centre).Length<=Math.Max(5,a.Radius*.005);
        }

        Layout Slide(Wall selected,int delta)
        {
            var shift=selected.NormalDir*delta;
            var move=new Dictionary<int,PlanPoint>();
            var rails=new HashSet<int>();
            foreach(int k in new[]{selected.start,selected.end})
            {
                var next=walls.Where(w=>w.id!=selected.id && (w.start==k || w.end==k)).ToList();
                bool cut=k==selected.start?selected.breakStart:selected.breakEnd;
                var desired=(k==selected.start?selected.P:selected.Q)+shift;
                if(!cut && selected.Shared && next.Count==2 && ThroughPair(next[0],next[1],k))
                {
                    var carrier=Wall.Edge(selected.P+shift,selected.Q+shift,selected.bow);
                    var crossings=next.SelectMany(w=>CarrierCrossings(carrier,w)
                        .Where(p=>w.Distance(p)<1.1)).OrderBy(p=>(p-desired).Length).ToArray();
                    if(crossings.Length==0)throw new LayoutError("隔墙到头了，请往回拖一点。");
                    move[k]=crossings[0].Grid;
                    foreach(var w in next)rails.Add(w.id);
                    continue;
                }
                if(next.Count>1 || cut && next.Count>0 ||
                    next.Any(w=>Math.Abs(w.Away(k).Cross(selected.Away(k)))<.001))continue;
                move[k]=desired;
            }
            return Relocate(move,selected,shift,rails);
        }
        Layout Relocate(Dictionary<int,PlanPoint> move,Wall selected,PlanPoint shift,HashSet<int> rails=null)
        {
            var edges=new List<Wall>();
            foreach(var w in walls)
            {
                bool primary=w.id==selected.id;
                var a=move.TryGetValue(w.start,out var start)?start:primary?w.P+shift:w.P;
                var b=move.TryGetValue(w.end,out var end)?end:primary?w.Q+shift:w.Q;
                if((b-a).Dot(w.Q-w.P)<=0 && (move.ContainsKey(w.start)||move.ContainsKey(w.end)))
                    throw new LayoutError("碰到另一端墙角了，请往回拖一点。");
                double rise=w.bow;
                if(rise!=0 && rails!=null && (rails.Contains(w.id) || primary && rails.Count>0))
                {
                    // Re-trim an arc on its original circle, preserving radius and curvature.
                    var center=primary?w.Centre+shift:w.Centre;
                    rise=Math.Sign(rise)*(w.Radius-(center-(a+b)*.5).Length);
                    if(((a+b)*.5-center).Dot((b-a).Unit.Left)*Math.Sign(w.bow)<-1)
                        throw new LayoutError("弧墙已到半圆，请减小移动距离。");
                }
                edges.Add(Wall.Edge(a,b,rise,w));
                if(primary && !move.ContainsKey(w.start))edges.Add(Wall.Edge(w.P,a));
                if(primary && !move.ContainsKey(w.end))edges.Add(Wall.Edge(w.Q,b));
            }
            return Arrange(edges,false);
        }

        public bool CanRound(int key)
        {
            var pair=walls.Where(w=>w.start==key || w.end==key).ToArray();
            return pair.Length==2 && pair.All(w=>w.bow==0) && Math.Abs(pair[0].Away(key).Cross(pair[1].Away(key)))>.05;
        }
        public Layout RoundCorner(int key,int radius)
        {
            if(!CanRound(key))throw new LayoutError("请选择两段直墙相接的墙角。");
            if(radius<Thickness)throw new LayoutError("再往里拖一点，圆角半径至少 16 厘米。");
            var pair=walls.Where(s=>s.start==key || s.end==key).ToArray();
            var a=pair[0];var b=pair[1];
            var p=key==a.start?a.P:a.Q;
            var u=a.Away(key);var v=b.Away(key);
            double half=Math.Acos(u.Dot(v))*.5, trim=radius/Math.Tan(half);
            if(trim>Math.Min(a.Length,b.Length)-Thickness)throw new LayoutError("圆角太大，请往墙角拖回一点。");
            var s=p+u*trim;var t=p+v*trim;
            Wall Shorten(Wall w,PlanPoint n)=>Wall.Edge(w.start==key?n:w.P,w.end==key?n:w.Q,0,w);
            var edges=walls.Select(w=>w.id==a.id?Shorten(a,s):w.id==b.id?Shorten(b,t):w).ToList();
            edges.Add(Wall.Edge(s,t,Math.Sign(u.Cross(v))*radius*(1-Math.Sin(half))));
            return Arrange(edges,false);
        }

        Layout SplitEdge(Wall w,int a,int b)
        {
            var parts=new[]{w.a,a,b,w.b}.Distinct().ToArray();
            var list=walls.Where(s=>s.id!=w.id).ToList();
            for(int i=1;i<parts.Length;i++)
            {
                var part=w.Portion((parts[i-1]-w.a)/(double)w.Length,(parts[i]-w.a)/(double)w.Length,true);
                if(i>1)part.id=0;
                list.Add(part);
            }
            return Arrange(list,false);
        }
        bool MergeTarget(Wall w,out Wall merged,out int other)
        {
            merged=default;other=0;
            foreach(int key in new[]{w.start,w.end})
            {
                if(!(key==w.start?w.breakStart:w.breakEnd))continue;
                var adjacent=walls.Where(s=>s.id!=w.id && (s.start==key || s.end==key)).ToArray();
                if(adjacent.Length!=1)continue;
                var n=adjacent[0];
                if(w.Away(key).Dot(n.Away(key))>-.99998 || (w.bow==0)!=(n.bow==0))continue;
                var far=n.start==key?n.Q:n.P;
                var p=key==w.start?far:w.P;var q=key==w.end?far:w.Q;
                double rise=0;
                if(w.bow!=0)
                {
                    double angle=Math.Abs(w.Sweep)+Math.Abs(n.Sweep);
                    if(angle>Math.PI+.001 || (w.Centre-n.Centre).Length>Math.Max(5,w.Radius*.005))continue;
                    rise=Math.Sign(w.bow)*(q-p).Length*.5*Math.Tan(angle*.25);
                }
                merged=Wall.Edge(p,q,rise,w);
                bool mark=n.start==key?n.breakEnd:n.breakStart;
                if(key==w.start)merged.breakStart=mark;else merged.breakEnd=mark;
                other=n.id;return true;
            }
            return false;
        }
        Layout MergeEdges(Wall w)
        {
            var p=this;
            while(p.MergeTarget(w,out var merged,out int other))
            {
                p=p.Arrange(p.walls.Where(s=>s.id!=other).Select(s=>s.id==w.id?merged:s).ToList(),false);
                w=p.GetWall(w.id);
            }
            return p;
        }
    }
}
