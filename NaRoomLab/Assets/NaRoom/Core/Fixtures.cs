using System;
using System.Collections.Generic;
using System.Linq;

namespace NaRoom
{
    public enum FixtureKind { Door, Window, Skirt, Stairs, Roof, Column, Beam }

    // Keep zero as the previous appearance for existing saved scenes.
    public enum Craft { Original, Jiangnan, Kyoto, Classical, Gothic, Deco }

    // Millimetres. Doors and windows refer to the opening ID, not its generated
    // fragments. Skirting refers to the room. Other tools keep two plan points.
    [Serializable]
    public struct Fixture
    {
        public FixtureKind kind;
        public int id,anchor,style,x,z,endX,endZ,elevation,width,height,count,rows,overhang;
        public bool detail,reverse,plain;
        public Craft craft;
        public bool shut;
        public bool interactive,sliding,localOnly;
        public int swingDegrees,motionMs;
        public bool Operable=>interactive && Frame && (kind==FixtureKind.Window || style>0);
        public int Swing=>swingDegrees==0?90:Math.Max(15,Math.Min(110,swingDegrees));
        public int DurationMs=>motionMs==0?550:Math.Max(150,Math.Min(2000,motionMs));
        // Zero keeps free roofs in old scenes. -1 follows the floor union, positive values follow a room.
        public int roofScope;
        public bool fixedRoofDetail,independent;
        public bool AutoRoofDetail=>kind==FixtureKind.Roof && style>0 && !plain && !fixedRoofDetail &&
            (craft==Craft.Jiangnan || craft==Craft.Kyoto);
        public bool CanDress => kind>=FixtureKind.Door && kind<=FixtureKind.Beam;
        public bool Dressed => CanDress && craft!=Craft.Original;
        public bool DoorClosed => Dressed && kind==FixtureKind.Door && style>0 && shut;
        // 0 is the legacy automatic orientation. Freeze the original ridge on first edit.
        public int ridgeAxis;
        public int MainAxis => ridgeAxis==0?(Math.Abs(endZ-z)>Math.Abs(endX-x)?2:1):ridgeAxis;
        public bool RidgeAlongZ => (MainAxis==2)^reverse;
        public int Run => (int)Math.Round(Math.Sqrt((double)(x-endX)*(x-endX)+(double)(z-endZ)*(z-endZ)));
        public int Steps => count==0 ? Math.Max(4,(height+174)/175) : count;
        public bool Frame => kind==FixtureKind.Door || kind==FixtureKind.Window;
        public int StyleCount => kind==FixtureKind.Roof?5:
            kind==FixtureKind.Stairs || kind==FixtureKind.Window?4:
            kind==FixtureKind.Door || kind==FixtureKind.Column?3:
            kind==FixtureKind.Skirt || kind==FixtureKind.Beam?2:0;
        public static Fixture Make(FixtureKind kind,int style=0)
        {
            var f=new Fixture{kind=kind,style=style,detail=true};
            switch(kind)
            {
                case FixtureKind.Door: f.width=72; break;
                case FixtureKind.Window: f.width=55; f.count=style==0?1:style==1?2:3; f.rows=style==2?2:1; break;
                case FixtureKind.Skirt: f.width=18; f.height=105; break;
                case FixtureKind.Stairs: f.width=1100; f.height=2800; break;
                case FixtureKind.Roof: f.elevation=Layout.Height+100; f.height=style==0?160:1400; f.overhang=250; break;
                case FixtureKind.Column: f.height=2800; f.width=320; break;
                case FixtureKind.Beam: f.elevation=2500; f.width=220; f.height=300; break;
            }
            return f;
        }
    }

    public struct Portal
    {
        // A non-axial opening is cut on the unfolded wall. The same stations
        // locate its mesh, trim, collider and editor handles in the plan.
        public Wall path;
        public bool vertical;
        public int line,left,right,bottom,top,thickness;
    }

    public sealed partial class Layout
    {
        public List<Fixture> fixtures=new List<Fixture>();
        public Portal PortalAt(int anchor)
        {
            var d=openings.Find(o=>o.id==anchor);
            if(d.id!=0)
            {
                var w=GetWall(d.wall);
                return new Portal{path=w.free?w:default,vertical=w.vertical,line=w.free?0:w.line,left=w.a+d.Left,right=w.a+d.Right,top=d.height,thickness=Thickness};
            }
            var c=cuts.Find(t=>t.id==anchor);
            if(c.id==0 || c.axis==1 || c.depth!=0 || c.shape!=Aperture.Rectangle) throw new LayoutError("请点墙面或竖直的贯穿洞口。");
            var h=Host(c);
            return new Portal {path=c.wall && GetWall(c.host).free?GetWall(c.host):default,vertical=c.axis==0,line=(h.Min(c.axis)+h.Max(c.axis))/2,
                left=c.left,right=c.right,bottom=c.bottom,top=c.top,thickness=h.Max(c.axis)-h.Min(c.axis)};
        }

        void PruneFixtures()
        {
            fixtures.RemoveAll(f=>f.kind==FixtureKind.Skirt?!rooms.Exists(r=>r.id==f.anchor):
                f.Frame && !openings.Exists(o=>o.id==f.anchor) && !cuts.Exists(c=>c.id==f.anchor));
        }

        public Layout RemoveFixture(int id)
        {
            var p=Copy();
            if(p.fixtures.RemoveAll(f=>f.id==id)!=1) throw new LayoutError("请重新选择构件。");
            p.FollowRoofs();
            return p;
        }

        public Layout DressBuilding(Craft craft)
        {
            if(!Enum.IsDefined(typeof(Craft),craft)) throw new LayoutError("请选择有效风格。");
            var p=Copy();
            for(int i=0;i<p.fixtures.Count;i++)
            {
                var f=p.fixtures[i];
                if(!f.CanDress) continue;
                f.craft=craft;
                if(craft==Craft.Original) f.shut=false;
                p.fixtures[i]=f;
            }
            return p;
        }

        public int SameSupport(Fixture f)
        {
            if(f.kind!=FixtureKind.Column && f.kind!=FixtureKind.Beam)return 0;
            return fixtures.Find(g=>g.id!=f.id && g.kind==f.kind && g.elevation==f.elevation &&
                g.height==f.height && g.width==f.width &&
                (g.x==f.x && g.z==f.z && (f.kind==FixtureKind.Column || g.endX==f.endX && g.endZ==f.endZ)
                || f.kind==FixtureKind.Beam && g.x==f.endX && g.z==f.endZ && g.endX==f.x && g.endZ==f.z)).id;
        }
        void CheckPlacement(Fixture f)
        {
            if(SameSupport(f)!=0)throw new LayoutError("这里已有相同尺寸的梁或柱，请移开后再放。");
            if(hasUpper && Linked(f))CheckFootprint(f);
        }
        public Layout SetFixture(Fixture f)
        {
            if(!Enum.IsDefined(typeof(Craft),f.craft)) throw new LayoutError("请选择有效风格。");
            var p=Copy();
            if(f.kind==FixtureKind.Roof && f.roofScope!=0)
            {
                var fit=f;
                if(!SeatRoof(ref fit) || fit.x!=f.x || fit.z!=f.z || fit.endX!=f.endX || fit.endZ!=f.endZ ||
                   f.elevation!=fit.elevation) f.roofScope=0;
            }
            if(f.kind==FixtureKind.Roof && f.ridgeAxis==0)
            {
                var old=p.fixtures.Find(v=>v.id==f.id);
                f.ridgeAxis=old.id==0?f.MainAxis:old.MainAxis;
            }
            if(f.Frame)
            {
                var hole=p.PortalAt(f.anchor);
                if(f.Operable && hole.path.bow!=0)throw new LayoutError("弧墙只能装固定门窗，请先关闭交互。");
                if(hole.right-hole.left<200 || hole.top-hole.bottom<200)
                    throw new LayoutError("洞口太小，请先将宽高扩大到 20 厘米以上。");
                var cut=p.cuts.Find(c=>c.id==f.anchor);
                if(cut.id!=0 && p.IntersectsOtherCut(cut))
                    throw new LayoutError("洞口相交，请先调整切洞再装框。");
                if(f.kind==FixtureKind.Door && hole.bottom!=0)
                    throw new LayoutError("门需要落地的洞口，请选门洞或直接点墙。");
            }
            if(f.kind==FixtureKind.Skirt && !rooms.Any(r=>r.id==f.anchor)) throw new LayoutError("请点房间内的地面。");
            if(f.anchor!=0 && f.id==0) f.id=p.fixtures.Find(a=>a.anchor==f.anchor).id;
            if(f.id!=0 && !p.fixtures.Exists(a=>a.id==f.id)) throw new LayoutError("构件已改变，请重新选择。");
            if(f.style<0 || f.style>=f.StyleCount || f.elevation < -Limit || f.elevation>Limit ||
                f.x < -Limit || f.x>Limit || f.z < -Limit || f.z>Limit ||
                f.endX < -Limit || f.endX>Limit || f.endZ < -Limit || f.endZ>Limit)
                throw new LayoutError("构件已超出范围。");
            if(f.kind!=FixtureKind.Roof && (f.width<5 || f.width>20000) ||
               !f.Frame && (f.height<20 || f.height>50000)) throw new LayoutError("请检查构件宽高。");
            if(f.kind==FixtureKind.Window && (f.rows<1 || f.rows>10 || f.count<1 || f.count>12))
                throw new LayoutError("窗户支持 1–12 列和 1–10 行。");
            if(f.kind==FixtureKind.Stairs)
            {
                if(hasUpper && f.elevation==0 && !f.independent) f.height=StoreyRise;
                if(f.width<400 || f.Steps<4 || f.Steps>128 || f.Run<(f.style==3?700:500))
                    throw new LayoutError("楼梯至少宽 40 厘米，设 4–128 步。旋转梯半径至少 70 厘米。");
                if(f.style==3 && f.Steps<8) throw new LayoutError("旋转梯至少需要 8 步。");
            }
            if(f.kind==FixtureKind.Beam && f.Run<100) throw new LayoutError("拖出至少 10 厘米长的梁。");
            if(f.kind==FixtureKind.Roof && (Math.Abs(f.x-f.endX)<500 || Math.Abs(f.z-f.endZ)<500 ||
                f.overhang<0 || f.overhang>3000)) throw new LayoutError("屋顶长宽至少半米，出檐可调 0–3 米。");
            p.CheckPlacement(f);
            if(f.id==0) {f.id=p.nextId++; p.fixtures.Add(f);}
            else p.fixtures[p.fixtures.FindIndex(a=>a.id==f.id)]=f;
            if(f.kind==FixtureKind.Beam || f.kind==FixtureKind.Column) p.FollowRoofs();
            return p;
        }

        public Layout ResizePortal(Fixture f,int left,int right,int bottom,int top)
        {
            if(right-left<200 || top-bottom<200) throw new LayoutError("门窗宽高不能小于 20 厘米。");
            var door=openings.Find(d=>d.id==f.anchor);
            if(door.id!=0)
            {
                if(bottom!=0) throw new LayoutError("门洞必须落地。");
                return Door(door.wall,left+(right-left)/2,right-left,top,door.id);
            }
            var c=cuts.Find(v=>v.id==f.anchor);
            if(c.id==0) throw new LayoutError("请重新选择门窗。");
            var other=cuts.Find(k=>k.id!=c.id && k.wall && k.host==c.host &&
                k.left<right && k.right>left && k.bottom<top && k.top>bottom);
            if(c.wall && other.id!=0)throw new LayoutError("碰到旁边的洞口了，请缩小或移开。",other.id);
            c.left=left;c.right=right;c.bottom=bottom;c.top=top;
            return SetCut(c);
        }

        public Layout FitRoof(Fixture roof,int room=0)
        {
            roof.roofScope=room==0?-1:room;
            if(roof.kind!=FixtureKind.Roof || !SeatRoof(ref roof)) throw new LayoutError("请先画好房间，再贴合屋顶。");
            return SetFixture(roof);
        }

        // A click may cut the opening and install the frame in the same undo group.
        public Layout PlaceFrame(Fixture f,int wallId,int along,int span,int height,int sill)
        {
            if(!f.Frame || span<200 || span>Limit || height<200 || height>Height || sill<0 || sill>Height)
                throw new LayoutError("请检查门窗宽度、高度和窗台高度。");
            var w=GetWall(wallId);
            if(w.Length<span+Thickness) throw new LayoutError("这段墙不够宽，请缩小门窗或换一段墙。");
            int a=Math.Max(w.a+Half,Math.Min(along-span/2,w.b-Half-span));
            f.anchor=nextId;
            if(f.kind==FixtureKind.Door) return Door(w.id,a+span/2,span,height).SetFixture(f);
            if(sill+height>Height) throw new LayoutError("窗户超出墙高，请降低窗台或窗高。");
            var other=cuts.Find(c=>c.wall && c.host==w.id && c.left<a+span && c.right>a && c.bottom<sill+height && c.top>sill);
            if(other.id!=0)throw new LayoutError("这里已有洞口，请直接点洞口装框，或移开一些。",other.id);
            return SetCut(new Cutout{host=w.id,axis=w.vertical?0:2,wall=true,positive=true,
                left=a,right=a+span,bottom=sill,top=sill+height}).SetFixture(f);
        }

        // The room is on one side of each span. Subtract ground-level openings
        // from that side, including shallow recesses on the matching wall face.
        public IEnumerable<(Wall wall,int side,int a,int b)> Skirting(Fixture f)
        {
            foreach(var w in walls)
            foreach(int side in new[]{-1,1})
            {
                if((side<0?w.minus:w.plus)!=f.anchor) continue;
                var gaps=new List<(int a,int b)>();
                foreach(var d in openings.Where(d=>d.wall==w.id)) gaps.Add((w.a+d.Left,w.a+d.Right));
                foreach(var c in cuts.Where(c=>c.wall && c.host==w.id && c.bottom<f.height && (c.depth==0 || c.positive==(side>0))))
                    gaps.Add((c.left,c.right));
                int Inset(int at)
                {
                    // A branch on the far side of the wall splits its id but not
                    // the visible face. At a re-entrant turn the two runs extend
                    // to the outside of the joint instead of stopping short.
                    if(walls.Any(o=>o.vertical!=w.vertical && o.line==at &&
                        (side<0?o.b:o.a)==w.line)) return Half;
                    if(walls.Any(o=>o.vertical==w.vertical && o.line==w.line && o.id!=w.id &&
                        (o.a==at || o.b==at) && (side<0?o.minus:o.plus)==f.anchor)) return 0;
                    if(walls.Any(o=>o.vertical!=w.vertical && o.line==at &&
                        (side<0?o.a:o.b)==w.line)) return -Half;
                    return Half;
                }
                int cursor=HasShapes?w.a:w.a+Inset(w.a), end=HasShapes?w.b:w.b-Inset(w.b);
                foreach(var gap in gaps.OrderBy(g=>g.a))
                {
                    if(cursor<gap.a) yield return (w,side,cursor,gap.a);
                    cursor=Math.Max(cursor,gap.b);
                }
                if(cursor<end) yield return (w,side,cursor,end);
            }
        }
    }
}
