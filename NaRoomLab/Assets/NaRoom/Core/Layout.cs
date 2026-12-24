using System;
using System.Collections.Generic;
using System.Linq;

namespace NaRoom
{
    // Floor coordinates are millimetres. A wall runs along +Z if vertical, otherwise +X.
    [Serializable]
    public struct Room : IEquatable<Room>
    {
        public int id, x0, z0, x1, z1;
        public long enclosedArea;
        // A non-rectangular room or slab opening carries a perimeter (x,z mm).
        // Legacy rectangles and ordinary room tiles have no contour. Unity can
        // deserialize a missing array as empty, so compare geometry by value.
        public int[] contour;
        public bool Profiled=>contour!=null && contour.Length>=6;
        // Odd-even containment also works for a concave room.
        public bool ContainsPoint(int x,int z)
        {
            if(x<=x0 || x>=x1 || z<=z0 || z>=z1)return false;
            if(!Profiled)return true;
            bool inside=false;
            for(int i=0;i<contour.Length;i+=2)
            {
                int j=(i+2)%contour.Length;
                int ax=contour[i],az=contour[i+1],bx=contour[j],bz=contour[j+1];
                long cross=(long)(bx-ax)*(z-az)-(long)(bz-az)*(x-ax);
                if(cross==0 && x>=Math.Min(ax,bx) && x<=Math.Max(ax,bx) &&
                    z>=Math.Min(az,bz) && z<=Math.Max(az,bz))return true;
                if((az>z)!=(bz>z) && (cross>0)==(bz>az))inside=!inside;
            }
            return inside;
        }
        public bool Equals(Room r)=>id==r.id && x0==r.x0 && x1==r.x1 && z0==r.z0 && z1==r.z1 &&
            enclosedArea==r.enclosedArea && (ReferenceEquals(contour,r.contour) ||
            !Profiled && !r.Profiled || Profiled && r.Profiled && contour.SequenceEqual(r.contour));
        public override bool Equals(object obj)=>obj is Room r && Equals(r);
        public override int GetHashCode()=>id^(x0*397)^x1^(z0*17)^z1;
        public long Area => enclosedArea > 0 ? enclosedArea : (long)(x1 - x0) * (z1 - z0);
        public int Low(bool vertical) => vertical ? x0 : z0;
        public int High(bool vertical) => vertical ? x1 : z1;
        public void SetLow(bool vertical, int n) { if (vertical) x0 = n; else z0 = n; }
        public void SetHigh(bool vertical, int n) { if (vertical) x1 = n; else z1 = n; }
    }

    [Serializable]
    public struct Corner
    {
        public int id, x, z;
    }

    [Serializable]
    public partial struct Wall
    {
        public int id, start, end, line, a, b, minus, plus;
        public bool vertical;
        // Axial walls retain the original scene representation (including door stations).
        // Free walls store two endpoints and a signed rise left of the directed chord.
        public bool free;
        public int ax,az,bx,bz;
        public double bow;
        // Only explicit user cuts survive normalization of a straight run.
        public bool breakStart,breakEnd;
        public bool Shared => minus != 0 && plus != 0 && minus != plus;
        public bool Exterior => (minus == 0) != (plus == 0);
        public int Length => b - a;
        public int LowX => free?Math.Min(ax,bx):vertical ? line : a;
        public int HighX => free?Math.Max(ax,bx):vertical ? line : b;
        public int LowZ => free?Math.Min(az,bz):vertical ? a : line;
        public int HighZ => free?Math.Max(az,bz):vertical ? b : line;
        public int Along(int x, int z) => free?(int)Math.Round(Project(new PlanPoint(x,z))*Length):vertical ? z : x;
        public int Normal(int x, int z) => vertical ? x : z;
        public bool Contains(int coord) => coord >= a && coord <= b;
    }

    [Serializable]
    public struct Opening
    {
        public int id, wall, offset, width, height;
        public int Left => offset - width / 2;
        public int Right => Left + width;
    }

    public sealed class LayoutError : Exception
    {
        // Stable opening id in the original plan, independent of rebuilt wall ids.
        public readonly int opening;
        public LayoutError(string reason,int opening=0) : base(reason) {this.opening=opening;}
    }

    [Serializable]
    public sealed partial class Layout
    {
        public const int Thickness = 160, Half = Thickness / 2, Height = 2800;
        public const int MinRoom = 500, Limit = 1000000;
        public List<Room> rooms = new List<Room>();
        public List<Wall> walls = new List<Wall>();
        public List<Corner> corners = new List<Corner>();
        public List<Opening> openings = new List<Opening>();
        // Legacy scenes contain rectangular rooms without floor tiles.
        public List<Room> openRooms = new List<Room>();
        public List<Fixture> pausedTrim = new List<Fixture>();
        public List<Room> tiles = new List<Room>();
        public List<Block> solids = new List<Block>();
        public List<Room> Floors => tiles != null && tiles.Count != 0 ? tiles : rooms;
        public Room Interior(Room r) => Floors.Where(t => t.id == r.id).OrderByDescending(t => t.Area).First();
        public int nextId = 1;

        // Edits always return a new snapshot. Invalid previews never change the source.
        Layout Copy() => new Layout {
            rooms = new List<Room>(rooms), walls = new List<Wall>(walls),
            corners = new List<Corner>(corners), openings = new List<Opening>(openings),
            decor=new List<Furnishing>(decor ?? new List<Furnishing>()),
            hasUpper=hasUpper,floorGaps=new List<Room>(floorGaps ?? new List<Room>()),
            voids=new List<Room>(voids ?? new List<Room>()),
            finishes = new List<Finish>(finishes ?? new List<Finish>()),
            openRooms = new List<Room>(openRooms ?? new List<Room>()),
            pausedTrim = new List<Fixture>(pausedTrim ?? new List<Fixture>()),
            tiles = new List<Room>(tiles ?? new List<Room>()),
            solids = new List<Block>(solids ?? new List<Block>()), nextId = nextId,
            cuts = cuts==null ? new List<Cutout>() : new List<Cutout>(cuts),
            fixtures = fixtures==null ? new List<Fixture>() : new List<Fixture>(fixtures)
        };

        public static Layout Sample()
        {
            var p = new Layout().Add(0, 0, 5000, 4000).Add(5000, 0, 8000, 4000);
            return p.Door(p.walls.Single(w => w.Shared).id, 2000, 1000);
        }

        public Layout Add(int x0, int z0, int x1, int z1)
        {
            int l=Math.Min(x0,x1), r=Math.Max(x0,x1), b=Math.Min(z0,z1), t=Math.Max(z0,z1);
            if (r-l < MinRoom || t-b < MinRoom) throw new LayoutError("房间的长和宽至少为 0.5 米。");
            if(HasShapes)return Rectangle(l,b,r,t);
            if (Floors.Any(f=>f.x1>l && f.x0<r && f.z1>b && f.z0<t))
                throw new LayoutError("房间重叠。在已有房间里分隔空间，请用画墙。");
            var p=Copy();
            p.Segment(false,b,l,r); p.Segment(false,t,l,r);
            p.Segment(true,l,b,t); p.Segment(true,r,b,t);
            return p.Rebuild();
        }

        public Layout Split(bool vertical, int line, int from, int to)
        {
            var p=Copy();
            p.Segment(vertical,line,Math.Min(from,to),Math.Max(from,to));
            if(HasShapes)return Arrange(p.walls,true);
            return p.Rebuild();
        }

        public Layout DivideWall(int id,int first,int last)
        {
            var w=GetWall(id);
            int a=Math.Min(first,last),b=Math.Max(first,last);
            if(a<w.a || b>w.b || (a==w.a && b==w.b) || a==b && (a==w.a || a==w.b))
                throw new LayoutError("请在墙段内部点一下，或沿墙拖出一段。");
            foreach(int u in new[]{a,b})
            {
                if(u==w.a || u==w.b)continue;
                if(u-w.a<Thickness || w.b-u<Thickness || (b!=a && b-a<Thickness))
                    throw new LayoutError("两个分点之间至少留 16 厘米。");
                var conflict=openings.Find(d=>d.wall==id && u>w.a+d.Left-Half && u<w.a+d.Right+Half).id;
                if(conflict==0)conflict=cuts.Find(c=>c.wall && c.host==id && u>c.left-Half && u<c.right+Half).id;
                if(conflict!=0)throw new LayoutError("分段位置需离洞口边缘至少 0.08 m。",conflict);
            }
            if(HasShapes)return SplitEdge(w,a,b);
            return Copy().Rebuild(divide:w,first:a,last:b);
        }

        public bool CanJoin(Wall w)=>HasShapes?MergeTarget(w,out _,out _):walls.Any(s=>s.vertical==w.vertical && s.line==w.line &&
            (w.breakStart && s.b==w.a || w.breakEnd && s.a==w.b) &&
            !walls.Any(t=>t.vertical!=w.vertical && t.line==(s.b==w.a?w.a:w.b) && t.Contains(w.line)));

        public Layout JoinWall(int id)
        {
            var w=GetWall(id);
            if(!CanJoin(w))throw new LayoutError("与隔墙相交的接点需要保留。");
            if(HasShapes)return MergeEdges(w);
            var p=Copy();
            bool Clear(int at)=>(w.breakStart && at==w.a || w.breakEnd && at==w.b) &&
                !walls.Any(s=>s.vertical!=w.vertical && s.line==at && s.Contains(w.line));
            for(int i=0;i<p.walls.Count;i++)
            {
                var s=p.walls[i];
                if(s.vertical!=w.vertical || s.line!=w.line)continue;
                if(s.breakStart && Clear(s.a))s.breakStart=false;
                if(s.breakEnd && Clear(s.b))s.breakEnd=false;
                p.walls[i]=s;
            }
            return p.Rebuild();
        }

        void Segment(bool vertical, int line, int a, int b)
        {
            if (a < -Limit || b > Limit || line < -Limit || line > Limit || b-a < Thickness)
                throw new LayoutError("墙长至少 16 厘米，且不能超出绘制范围。");
            walls.Add(new Wall {vertical=vertical,line=line,a=a,b=b});
        }

        public Layout RemoveWall(int id)
        {
            GetWall(id);
            var p=Copy();
            p.walls.RemoveAll(w=>w.id==id);
            p.openings.RemoveAll(d=>d.wall==id);
            p.cuts.RemoveAll(c=>c.wall && c.host==id);
            if(HasShapes)return p.Arrange(p.walls,true);
            return p.Rebuild();
        }

        public Wall GetWall(int id)
        {
            int i = walls.FindIndex(w => w.id == id);
            if (i < 0) throw new LayoutError("这段墙已改变，请重新选择。");
            return walls[i];
        }

        public Layout Door(int wallId, int along, int width, int height = 2100, int replace = 0)
        {
            var wall = GetWall(wallId);
            if (!wall.Contains(along)) throw new LayoutError("门洞中心超出墙段。");
            var p = Copy();
            if (replace != 0 && p.openings.RemoveAll(d => d.id == replace) != 1)
                throw new LayoutError("门洞已改变，请重新选择。");
            if(replace!=0 && p.fixtures.Exists(f=>f.anchor==replace) && (width<200 || height<200))
                throw new LayoutError("已装框的洞口宽高至少 20 厘米。");
            var door = new Opening { id = replace == 0 ? p.nextId++ : replace, wall = wallId,
                offset = along - wall.a, width = width, height = height };
            p.Insert(door);
            p.ValidateCuts();
            return p;
        }

        public Layout CloseDoor(int id)
        {
            var p = Copy();
            if (p.openings.RemoveAll(d => d.id == id) != 1) throw new LayoutError("请选择现有门洞。");
            p.PruneFixtures();
            return p;
        }

        void Insert(Opening d)
        {
            var w = GetWall(d.wall);
            if(w.free)CheckReveal(w,w.a+d.Left,w.a+d.Right,d.id);
            if (d.width < 100 || d.width > w.Length || d.height < 100 || d.height > Height)
                throw new LayoutError("门洞尺寸超出墙面。",d.id);
            if (d.Left < Half || d.Right > w.Length - Half)
                throw new LayoutError("门洞碰到墙角或隔墙，请移开或缩小门宽。",d.id);
            var neighbor=openings.Find(q=>q.wall==d.wall && d.Left<q.Right && q.Left<d.Right);
            if(neighbor.id!=0)throw new LayoutError("两个门洞重叠了，请沿墙错开。",neighbor.id);
            openings.Add(d);
        }

        // The clicked outside edge determines the side and width. Add the room and
        // its connection as one immutable edit so an invalid doorway leaves nothing behind.
        public Layout AttachRoom(int id, int depth = 3000)
        {
            var w = GetWall(id);
            if(w.free)throw new LayoutError("请用「画墙」沿这段墙围出新房间。");
            if (!w.Exterior) throw new LayoutError("请点房子最外侧的一段墙。");
            if (depth < MinRoom || depth > Limit) throw new LayoutError("新房间至少需要半米进深。");
            int far = w.line + (w.plus == 0 ? depth : -depth);
            int left = w.vertical ? Math.Min(w.line,far) : w.a;
            int right = w.vertical ? Math.Max(w.line,far) : w.b;
            int bottom = w.vertical ? w.a : Math.Min(w.line,far);
            int top = w.vertical ? w.b : Math.Max(w.line,far);
            if (walls.Any(s=>s.HighX>left && s.LowX<right && s.HighZ>bottom && s.LowZ<top) ||
                Floors.Any(f=>f.x1>left && f.x0<right && f.z1>bottom && f.z0<top))
                throw new LayoutError("外面没有足够的空地。用「建房」拖一个小一点的房间。");
            var p = this;
            if (!openings.Any(o=>o.wall==id))
            {
                if (w.Length < 1000 + Thickness) throw new LayoutError("这段墙放不下 1 米宽的门。换一段长墙，或用「建房」手动画。");
                p = Door(id,w.a+w.Length/2,1000);
            }
            return p.Add(left,bottom,right,top);
        }

        // A drag owns exactly the span between two junctions. Never translate a
        // collinear neighbour or slide a door just because its host got shorter.
        // A single segment can set the entire width only on a full edge.
        public bool TryClearSpan(int wallId,int roomId,out int span)
        {
            span=0;
            var w=GetWall(wallId);
            if(roomId==0 || w.minus!=roomId && w.plus!=roomId) return false;
            var r=rooms.Find(s=>s.id==roomId);
            if(r.id==0 || r.Area!=(long)(r.x1-r.x0)*(r.z1-r.z0) ||
                w.a!=r.Low(!w.vertical) || w.b!=r.High(!w.vertical) ||
                w.line!=(w.minus==roomId?r.High(w.vertical):r.Low(w.vertical))) return false;
            span=r.High(w.vertical)-r.Low(w.vertical)-Thickness;
            return span>0;
        }

        public Layout ResizeRoom(int wallId,int roomId,int span)
        {
            if(span<MinRoom-Thickness || span>Limit*2 || !TryClearSpan(wallId,roomId,out int previous))
                throw new LayoutError("请选择矩形房间的一条完整墙边，净尺寸至少 340 毫米。");
            return Push(wallId,(GetWall(wallId).minus==roomId?1:-1)*(span-previous));
        }

        public Layout Push(int id, int delta)
        {
            var w = GetWall(id);
            if (delta == 0) return this;
            if (Math.Abs((long)delta) > Limit * 2) throw new LayoutError("移动距离超出范围。");
            if(HasShapes)return Slide(w,delta);
            int dest = w.line + delta, low = Math.Min(w.line,dest), high = Math.Max(w.line,dest);
            bool pinStart=false, pinEnd=false;
            foreach (var s in walls)
            {
                if (s.id==id) continue;
                if (s.vertical==w.vertical && s.line==w.line)
                {
                    pinStart |= s.end==w.start;
                    pinEnd |= s.start==w.end;
                }
                // Test the full path, even if a fast mouse skips over the obstacle.
                else if (s.vertical==w.vertical
                    ? s.line>low && s.line<high && s.b>w.a && s.a<w.b
                    : s.line>w.a && s.line<w.b && s.b>low && s.a<high)
                    throw new LayoutError("前面有墙挡住了，请往回拖一点。");
            }
            bool Follows(int key) => key==w.start && !pinStart || key==w.end && !pinEnd;
            // When a recessed facade passes its neighbour, the short return
            // changes direction. The long party wall still ends at the fixed
            // neighbour. A plain corner of a room must never turn inside out.
            var crossing=new Dictionary<int,int>();
            foreach(var side in walls)
            {
                if(side.vertical==w.vertical)continue;
                bool atStart=Follows(side.start),atEnd=Follows(side.end);
                if(!(atStart && dest>side.b || atEnd && dest<side.a))continue;
                int end=atStart?side.start:side.end, joint=atStart?side.b:side.a;
                bool outside=walls.Any(q=>q.vertical==w.vertical && q.line==joint &&
                    (end==w.start?q.b==w.a:q.a==w.b));
                if(!outside)throw new LayoutError("不能把墙拖过房间的另一面墙。");
                if(openings.Any(o=>o.wall==side.id) || cuts.Any(c=>c.wall && c.host==side.id))
                    throw new LayoutError("转角短墙上有门窗或洞口，请先移开。");
                crossing[end]=joint;
            }
            var p = Copy();
            for (int i=0;i<p.corners.Count;i++)
            {
                var c=p.corners[i];
                if (!Follows(c.id)) continue;
                if (w.vertical) c.x=dest; else c.z=dest;
                p.corners[i]=c;
            }
            for (int i=0;i<p.walls.Count;i++)
            {
                var s=p.walls[i];
                if (s.id==id) s.line=dest;
                else if (s.vertical!=w.vertical)
                {
                    if (Follows(s.start))
                        s.a=crossing.TryGetValue(s.start,out int limit) && s.b!=limit?limit:dest;
                    if (Follows(s.end))
                        s.b=crossing.TryGetValue(s.end,out int stop) && s.a!=stop?stop:dest;
                    if(s.Length<0)
                    {
                        (s.a,s.b)=(s.b,s.a);
                        (s.breakStart,s.breakEnd)=(s.breakEnd,s.breakStart);
                    }
                    if(s.Length==0 && (openings.Exists(o=>o.wall==s.id) || cuts.Any(c=>c.wall && c.host==s.id)))
                        throw new LayoutError("转角短墙上有门窗或洞口，请先移开。");
                    if(s.Length>0 && s.Length<Thickness)
                        throw new LayoutError("请与旁边的墙对齐，或留出至少 16 厘米。");
                }
                p.walls[i]=s;
            }
            for (int i=0;i<p.openings.Count;i++)
            {
                var d=p.openings[i];
                var host=GetWall(d.wall);
                if (host.vertical==w.vertical || !Follows(host.start)) continue;
                d.offset+=host.a-p.GetWall(d.wall).a;
                if (d.Left<Half) throw new LayoutError("快碰到旁边的门了。请往回拖，或先移门。",d.id);
                p.openings[i]=d;
            }
            p.walls.RemoveAll(s=>s.Length==0);
            // At a T or cross, leave the old joint in place and bridge the step.
            // Rebuild merges any overlap with an existing perpendicular wall.
            if (pinStart) p.Segment(!w.vertical,w.a,low,high);
            if (pinEnd) p.Segment(!w.vertical,w.b,low,high);
            var result=p.Rebuild(w);
            if (result.rooms.Count<rooms.Count)
                throw new LayoutError("这次移动会拆开房间，请缩短距离。");
            return result;
        }

        // Snap a pointer in the thin forbidden band onto the exact join.
        // Numeric dimensions and the underlying Push operation remain exact.
        public int SnapWallDelta(int id,int delta)
        {
            if(delta==0)return 0;
            var w=GetWall(id);
            if(w.free)return Math.Abs(delta)<Thickness && (w.breakStart || w.breakEnd)?0:delta;
            int best=Thickness,step=delta;
            foreach(var other in walls)
            {
                if(other.free || other.vertical!=w.vertical || other.id==id || other.a>w.b || other.b<w.a)continue;
                int d=other.line-w.line;
                if(d!=0 && Math.Sign(d)!=Math.Sign(delta))continue;
                int difference=Math.Abs(d-delta);
                if(difference<best && (d==0 || other.a==w.b || other.b==w.a))
                {best=difference;step=d;}
            }
            return step;
        }

    }
}
