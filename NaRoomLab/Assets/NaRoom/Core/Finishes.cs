using System;
using System.Linq;
using System.Collections.Generic;

namespace NaRoom
{
    // wall == 0 applies to all interior faces of a room. side is the sign
    // of the wall's normal, independent of which room occupies that side.
    [Serializable]
    public struct Finish
    {
        public int room,wall,side,repeat,drop,angle;
        public Part part;
        public string material;
        public bool SameTarget(Finish other)=>other.part==part && other.room==room &&
            other.wall==wall && other.side==side;
    }

    public sealed partial class Layout
    {
        public List<Finish> finishes=new List<Finish>();
        public Layout Decorate(Finish coat,bool clear=false)
        {
            var p=Copy();
            if(coat.wall!=0)
            {
                GetWall(coat.wall);
                if(coat.part!=Part.Wall || Math.Abs(coat.side)!=1) throw new LayoutError("请点墙面正面或背面。");
                coat.room=0;
            }
            else if(!rooms.Any(r=>r.id==coat.room)) throw new LayoutError("请点房间地面。");
            if(coat.part!=Part.Floor && coat.part!=Part.Ceiling && coat.part!=Part.Wall ||
                !clear && (coat.repeat<50 || coat.repeat>20000 || coat.drop<0 || coat.drop>1000 || string.IsNullOrEmpty(coat.material)))
                throw new LayoutError("铺贴尺寸 50–20000 毫米，吊顶下降 0–1000 毫米。");
            p.finishes.RemoveAll(f=>coat.SameTarget(f));
            if(!clear) p.finishes.Add(coat);
            return p;
        }
        public Finish FinishAt(Part kind,int source,int side=0)
        {
            if(finishes==null || finishes.Count==0) return default;
            if(kind==Part.Wall)
            {
                var own=finishes.Find(f=>f.wall==source && f.side==side);
                if(own.wall!=0) return own;
                var w=GetWall(source);
                source=side<0?w.minus:w.plus;
                if(source==0) return default;
            }
            return finishes.Find(f=>f.part==kind && f.room==source && f.wall==0);
        }

        void FollowFinishes(List<Wall> input)
        {
            if(finishes.Count==0) return;
            var prior=finishes;
            finishes=prior.Where(f=>f.wall==0 && (rooms.Any(r=>r.id==f.room) ||
                openRooms.Any(r=>r.id==f.room))).ToList();
            // Split lines inherit their old finish. Merged spans prefer the largest contact.
            foreach(var w in walls)
            foreach(int side in new[]{-1,1})
            {
                int best=0;Finish take=default;
                foreach(var f in prior)
                {
                    if(f.wall==0 || f.side!=side) continue;
                    var old=input.Find(b=>b.id==f.wall);
                    if(w.free || old.free)
                    {
                        if(old.id==w.id) {best=1;take=f;break;}
                        continue;
                    }
                    if(old.id==0 || old.line!=w.line || old.vertical!=w.vertical) continue;
                    int length=Math.Min(old.b,w.b)-Math.Max(old.a,w.a);
                    if(length>best) {best=length;take=f;}
                }
                if(best>0) {take.wall=w.id;finishes.Add(take);}
            }
        }
    }
}
