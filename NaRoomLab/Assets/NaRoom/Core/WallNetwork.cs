using System;
using System.Collections.Generic;
using System.Linq;

namespace NaRoom
{
    public sealed partial class Layout
    {
        // Keep deliberate breaks, but merge repeated strokes and incidental seams.
        Layout Rebuild(Wall grabbed=default,Wall divide=default,int first=0,int last=0)
        {
            var input=walls;
            var doors=openings;
            var previous=corners.GroupBy(c=>(c.x,c.z)).ToDictionary(g=>g.Key,g=>g.Min(c=>c.id));
            var vertices=new Dictionary<(int,int),int>();
            var claimed=new HashSet<int>();
            corners=new List<Corner>();
            walls=new List<Wall>();
            openings=new List<Opening>();
            int Vertex(int x,int z)
            {
                if (vertices.TryGetValue((x,z),out int key)) return key;
                if (!previous.TryGetValue((x,z),out key)) key=nextId++;
                vertices.Add((x,z),key);
                corners.Add(new Corner {id=key,x=x,z=z});
                return key;
            }

            foreach (var group in input.GroupBy(w=>(w.vertical,w.line)))
            {
                bool vertical=group.Key.vertical;
                int line=group.Key.line;
                if (line < -Limit || line > Limit) throw new LayoutError("已超出绘制范围。");
                var marks=new HashSet<int>();
                foreach(var s in group)
                {
                    if(s.breakStart)marks.Add(s.a);
                    if(s.breakEnd)marks.Add(s.b);
                    if(s.id==divide.id && divide.id!=0)
                    {
                        if(first>s.a && first<s.b)marks.Add(first);
                        if(last>s.a && last<s.b)marks.Add(last);
                    }
                }
                var cuts=input.Where(s=>s.vertical!=vertical && s.Contains(line))
                    .Select(s=>s.line).Concat(marks).Distinct().OrderBy(n=>n).ToList();
                var spans=new List<Wall>();
                foreach (var s in group.OrderBy(w=>w.a))
                {
                    if (s.a < -Limit || s.b > Limit) throw new LayoutError("已超出绘制范围。");
                    int i=spans.Count-1;
                    if (i<0 || spans[i].b<s.a) spans.Add(s);
                    else
                    {
                        var tail=spans[i];
                        tail.b=Math.Max(tail.b,s.b);
                        spans[i]=tail;
                    }
                }
                foreach (var span in spans)
                {
                    int a=span.a;
                    foreach (int b in cuts.Where(n=>n>span.a && n<span.b).Concat(new[]{span.b}))
                    {
                        if (b-a<Thickness) throw new LayoutError("接点太近，请贴齐墙角或拉开至少 16 厘米。");
                        var source=group.FirstOrDefault(s=>s.id!=0 && s.b>a && s.a<b && !claimed.Contains(s.id));
                        var w=new Wall {vertical=vertical,line=line,a=a,b=b,
                            breakStart=marks.Contains(a),breakEnd=marks.Contains(b),
                            id=source.id==0 ? nextId++ : source.id,
                            start=vertical?Vertex(line,a):Vertex(a,line),
                            end=vertical?Vertex(line,b):Vertex(b,line)};
                        walls.Add(w);
                        claimed.Add(w.id);
                        a=b;
                    }
                }
            }

            for (int i=0;i<walls.Count;i++)
            for (int j=0;j<i;j++)
            {
                var u=walls[i]; var v=walls[j];
                int dx=Gap(u.LowX,u.HighX,v.LowX,v.HighX);
                int dz=Gap(u.LowZ,u.HighZ,v.LowZ,v.HighZ);
                if (dx<Thickness && dz<Thickness && (dx>0 || dz>0))
                    throw new LayoutError("墙面相距不足 16 厘米，请将接点对齐。");
            }
            foreach (var d in doors)
            {
                var prior=input.Find(s=>s.id==d.wall);
                int pos=prior.a+d.offset;
                if (prior.id==0 || pos+d.width/2>prior.b)
                    throw new LayoutError("推墙后放不下门洞，请先挪门。",d.id);
                var target=walls.Find(s=>s.vertical==prior.vertical && s.line==prior.line && s.Contains(pos));
                if (target.id==0) throw new LayoutError("门洞所在的墙已改变。",d.id);
                var moved=d;
                moved.wall=target.id;
                moved.offset=pos-target.a;
                Insert(moved);
            }
            RehostCuts(input);
            FindRooms(grabbed);
            FollowFinishes(input);
            ResumeTrim();
            FollowRoofs();
            return this;
        }

        void ResumeTrim()
        {
            foreach(var trim in pausedTrim.Where(f=>rooms.Any(r=>r.id==f.anchor)).ToArray())
            {
                fixtures.Add(trim);
                pausedTrim.Remove(trim);
            }
            pausedTrim.AddRange(fixtures.Where(f=>f.kind==FixtureKind.Skirt && openRooms.Any(r=>r.id==f.anchor)));
            PruneFixtures();
        }

        static int Gap(int a,int b,int c,int d) => Math.Max(0,Math.Max(a,c)-Math.Min(b,d));

        // A compressed grid has a cell between distinct wall coordinates. Its
        // size is independent of the snap step. Flood the exterior before rooms.
        void FindRooms(Wall moved)
        {
            if (walls.Count==0) { openRooms.AddRange(Floors); rooms.Clear(); tiles.Clear(); return; }
            int[] xs=corners.Select(c=>c.x).Distinct().OrderBy(n=>n).ToArray();
            int[] zs=corners.Select(c=>c.z).Distinct().OrderBy(n=>n).ToArray();
            int nx=xs.Length, nz=zs.Length;
            if ((long)nx*nz>1000000) throw new LayoutError("户型分段过多，请简化墙线。");
            var acrossX=new bool[nx+1,nz+1];
            var acrossZ=new bool[nx+1,nz+1];
            var tags=new int[nx+1,nz+1];
            int X(int x)=>Array.BinarySearch(xs,x);
            int Z(int z)=>Array.BinarySearch(zs,z);
            foreach (var w in walls)
            {
                if (w.vertical)
                    for (int i=Z(w.a)+1,end=Z(w.b);i<=end;i++) acrossX[X(w.line),i]=true;
                else
                    for (int i=X(w.a)+1,end=X(w.b);i<=end;i++) acrossZ[i,Z(w.line)]=true;
            }
            var queue=new Queue<(int x,int z)>();
            int label=0;
            void Enqueue(int x,int z)
            {
                if (tags[x,z]!=0) return;
                tags[x,z]=label;
                queue.Enqueue((x,z));
            }
            for (int x=0;x<=nx;x++)
            for (int z=0;z<=nz;z++)
            {
                if (tags[x,z]!=0) continue;
                label++;
                Enqueue(x,z);
                while (queue.Count!=0)
                {
                    var c=queue.Dequeue();
                    if (c.x>0 && !acrossX[c.x-1,c.z]) Enqueue(c.x-1,c.z);
                    if (c.z>0 && !acrossZ[c.x,c.z-1]) Enqueue(c.x,c.z-1);
                    if (c.x<nx && !acrossX[c.x,c.z]) Enqueue(c.x+1,c.z);
                    if (c.z<nz && !acrossZ[c.x,c.z]) Enqueue(c.x,c.z+1);
                }
            }
            // Merge consecutive equal horizontal spans into rectangular slabs.
            var parts=new List<Room>();
            var lastRow=new Dictionary<(int,int,int),int>();
            for (int z=1;z<nz;z++)
            for (int x=1;x<nx;)
            {
                int code=tags[x,z], a=x++;
                while (x<nx && tags[x,z]==code) x++;
                if (code==1) continue;
                var key=(code,a,x);
                if (lastRow.TryGetValue(key,out int index) && parts[index].z1==zs[z-1])
                {
                    var r=parts[index]; r.z1=zs[z]; parts[index]=r;
                }
                else
                {
                    lastRow[key]=parts.Count;
                    parts.Add(new Room{id=code,x0=xs[a-1],x1=xs[x-1],z0=zs[z-1],z1=zs[z]});
                }
            }
            var oldFloors=Floors;
            // During a push the two sides of the moving wall remain the same
            // rooms even when one consumes most of the other's old footprint.
            var ids=new int[label+1];
            var fresh=new List<Room>();
            var taken=new HashSet<int>();
            void Claim(int code,int id)
            {
                if(code>1 && id>0 && ids[code]==0 && taken.Add(id)) ids[code]=id;
            }
            var pushed=walls.Find(w=>w.id==moved.id);
            if(pushed.id!=0)
            {
                int x=X(pushed.LowX),z=Z(pushed.LowZ);
                Claim(pushed.vertical?tags[x,z+1]:tags[x+1,z],moved.minus);
                Claim(tags[x+1,z+1],moved.plus);
            }
            // Reserve the strongest matches globally before giving new ids to
            // split-off pieces. Unclosed rooms are only eligible on re-enclosure.
            var scores=new Dictionary<(int code,int id),long>();
            var visible=new HashSet<int>();
            void Match(IEnumerable<Room> previous,bool recovering)
            {
                scores.Clear();
                foreach(var old in previous)
                foreach(var patch in parts)
                {
                    long dx=Math.Min(old.x1,patch.x1)-Math.Max(old.x0,patch.x0);
                    long dz=Math.Min(old.z1,patch.z1)-Math.Max(old.z0,patch.z0);
                    if(dx<=0 || dz<=0) continue;
                    visible.Add(old.id);
                    var key=(patch.id,old.id);
                    scores.TryGetValue(key,out long score);
                    scores[key]=score+dx*dz;
                }
                foreach(var pair in scores.OrderByDescending(s=>s.Value).ThenBy(s=>s.Key.id).ThenBy(s=>s.Key.code))
                {
                    var k=pair.Key;
                    if(recovering && pair.Value*2<previous.Where(r=>r.id==k.id).Sum(r=>r.Area)) continue;
                    Claim(k.code,k.id);
                }
            }
            Match(oldFloors,false);
            Match(openRooms,true);
            openRooms.RemoveAll(r=>taken.Contains(r.id));
            openRooms.AddRange(oldFloors.Where(r=>!visible.Contains(r.id) && !taken.Contains(r.id)));
            foreach (var group in parts.GroupBy(p=>p.id))
            {
                var r=new Room {x0=group.Min(p=>p.x0),x1=group.Max(p=>p.x1),
                    z0=group.Min(p=>p.z0),z1=group.Max(p=>p.z1),enclosedArea=group.Sum(p=>p.Area)};
                if (r.x1-r.x0<MinRoom || r.z1-r.z0<MinRoom)
                    throw new LayoutError("闭合空间的长和宽至少为 0.5 米。");
                r.id=ids[group.Key]==0 ? nextId++ : ids[group.Key];
                ids[group.Key]=r.id;
                fresh.Add(r);
            }
            for (int i=0;i<parts.Count;i++) { var r=parts[i]; r.id=ids[r.id]; parts[i]=r; }
            rooms=fresh.OrderBy(r=>r.id).ToList();
            tiles=parts;
            for (int i=0;i<walls.Count;i++)
            {
                var w=walls[i];
                int x=X(w.LowX), z=Z(w.LowZ);
                w.minus=ids[w.vertical ? tags[x,z+1] : tags[x+1,z]];
                w.plus=ids[tags[x+1,z+1]];
                walls[i]=w;
            }
        }
    }
}
