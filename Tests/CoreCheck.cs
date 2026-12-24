using System;
using System.Linq;
using NaRoom;
using System.Collections.Generic;

static class CoreCheck
{
    static int assertions;
    static void Check(bool ok, string message)
    {
        assertions++;
        if (!ok) throw new Exception(message);
    }
    static void Conflict(int expected,Action test)
    {
        try { test(); }
        catch(LayoutError ex)
        {
            Check(expected!=0 && ex.opening==expected,"locate conflicting door or window");
            return;
        }
        throw new Exception("Conflicting edit was accepted");
    }
    static void Reject(Action test)
    {
        try { test(); } catch (LayoutError) { assertions++; return; }
        throw new Exception("Invalid edit was accepted");
    }
    static string Shape(Layout p) => string.Join("|",p.walls.Select(w =>
        $"{w.vertical}/{w.line}/{w.a}/{w.b}/{w.Shared}").OrderBy(x=>x));

    static void CourtyardJoins()
    {
        var court=new Layout().Add(0,12000,20000,18000).Add(0,4000,5000,12000)
            .Add(15000,4000,20000,12000).Add(0,0,7600,4000).Add(12400,0,20000,4000);
        var west=court.walls.Single(w=>w.vertical && w.line==0 && w.a==4000);
        var corner=court.walls.Single(w=>w.vertical && w.line==20000 && w.a==0);
        var plan=court.Bend(west.id,1500).MoveCorner(corner.start,18800,0).CircleRoom(10000,8000,2100);
        foreach(var r in plan.rooms.ToArray())
        {
            var cap=Fixture.Make(FixtureKind.Roof,r.x0==7900?4:r.z0==4000?2:3);
            cap.craft=Craft.Jiangnan;cap.overhang=660;cap.height=1900;
            plan=plan.FitRoof(cap,r.id);
        }
        void Inspect(Layout p)
        {
            var contacts=new Dictionary<(int,int,int,int),int>();
            var center=p.rooms.Single(r=>r.ContainsPoint(10000,8000));
            int count=0;
            foreach(var roof in p.fixtures)
            {
                var group=p.RoofGroup(roof);
                Check(group.Count==(roof.roofScope==center.id?1:5),"free-standing pavilion is isolated");
                var ring=p.RoofContours(roof,roof.overhang+Layout.Half,group,out var shared).Single();
                for(int k=0;k<ring.Length;k++)
                {
                    var a=ring[k];var b=ring[(k+1)%ring.Length];
                    Check((b-a).Length>.1,"positive length at shared eave");
                    if(!shared.Single()[k])continue;
                    var key=(b.X,b.Z,a.X,a.Z);
                    if(contacts.TryGetValue(key,out int other))
                    {
                        Check(other!=roof.roofScope,"junction between distinct rooms");
                        count++;contacts.Remove(key);
                    }
                    else contacts.Add((a.X,a.Z,b.X,b.Z),roof.roofScope);
                }
            }
            Check(count==4 && contacts.Count==0,"all four pairs have the same two endpoints");
        }
        Inspect(plan);
        Inspect(plan.Bend(west.id,2100));
        var north=plan.fixtures.Single(f=>f.z==12000);
        north.overhang=400;
        Inspect(plan.SetFixture(north));
        var removed=plan.RemoveFixture(north.id);
        Check(removed.fixtures.Count(r=>removed.RoofGroup(r).Count==2)==4,"removing north roof splits the group");
        var pair=new Layout().Add(0,0,6000,4300).Add(6000,0,9200,2600);
        foreach(var r in pair.rooms.ToArray())pair=pair.FitRoof(Fixture.Make(FixtureKind.Roof,2),r.id);
        Check(pair.fixtures.All(pair.UsesRoofContour),"the same joint solver handles two straight rooms");
        var detached=pair.fixtures[1];detached.elevation+=350;
        pair=pair.SetFixture(detached);
        Check(pair.fixtures.All(f=>pair.RoofGroup(f).Count==1),"independent roof height does not couple rooms");
    }

    static void ProfiledDuplex()
    {
        var rect=new Layout().Add(0,0,12000,9000);
        var end=rect.walls.Single(w=>w.vertical && w.line==12000);
        var tee=rect.Bend(end.id,-1800).DrawSegment(0,3700,13800,4500);
        var stem=tee.walls.Single(w=>w.Shared);
        var glazed=tee.PlaceFrame(Fixture.Make(FixtureKind.Door,1),stem.id,1800,950,2100,0)
            .PlaceFrame(Fixture.Make(FixtureKind.Window,3),stem.id,7100,3000,2400,0)
            .FitRoof(Fixture.Make(FixtureKind.Roof,3));
        foreach(int delta in new[]{-1100,-700,400,700,1300})
        {
            var moved=glazed.Push(stem.id,delta);
            Check(moved.rooms.Count==tee.rooms.Count && moved.walls.Count==tee.walls.Count,
                "angled T slides on the arc without return stubs");
            Check(Math.Abs(moved.rooms.Sum(r=>r.Area)-tee.rooms.Sum(r=>r.Area))<8000,
                "sliding the junction preserves the circle to millimetre precision");
            Check(moved.RoofContours(moved.fixtures.Last(),0).Count==1,"unbroken eave after sliding");
            foreach(var part in moved.fixtures.Where(f=>f.Frame))
            {
                var g=moved.PortalAt(part.anchor);var old=glazed.PortalAt(part.anchor);
                Check(g.path.id==stem.id && g.right-g.left==old.right-old.left,"attached opening width");
                var d=g.path.OnWall((g.left+g.right)/2)-old.path.OnWall((old.left+old.right)/2);
                Check(Math.Abs(d.Dot(stem.NormalDir)-delta)<2,"door and window travel with partition");
            }
            foreach(var r in moved.rooms)
            {
                var trim=Fixture.Make(FixtureKind.Skirt);trim.anchor=r.id;
                var runs=moved.Skirting(trim).Where(s=>s.wall.id==stem.id).ToList();
                Check(runs.Count==3,"trim clears both a doorway and a full-height window");
            }
        }
        Reject(()=>glazed.Push(stem.id,5500));
        var neighbors=tee;
        foreach(var support in tee.walls.Where(w=>w.bow!=0))
            neighbors=neighbors.PlaceFrame(Fixture.Make(FixtureKind.Window),support.id,support.Length/2,1350,1400,800);
        PlanPoint WindowCenter(Layout p,int anchor)
        {
            var port=p.PortalAt(anchor);
            return port.path.OnWall((port.left+port.right)*.5);
        }
        foreach(int delta in new[]{247,360,600,930,1250,-270,-600,-1350})
        {
            var trial=neighbors;
            for(int i=0;i<40;i++)
            {
                trial=trial.Push(stem.id,i%2==0?delta:-delta);
                foreach(var f in neighbors.fixtures)
                    Check((WindowCenter(trial,f.anchor)-WindowCenter(neighbors,f.anchor)).Length<1,
                        "sliding back and forth leaves adjacent curved glazing in place");
            }
        }
        var fork=rect.Split(true,6000,0,9000).DrawSegment(6000,3300,12000,5000);
        Check(fork.Push(fork.walls.Single(w=>w.free).id,500).walls.Count==fork.walls.Count,"two straight T junctions");
        void Flight(Layout plan,int x,int z,int a,int b)
        {
            var stair=Fixture.Make(FixtureKind.Stairs);
            stair.x=x;stair.z=z;stair.endX=a;stair.endZ=b;
            var low=plan.SetFixture(stair).Stack(out var up);
            low.CheckStairLinks(up);
            Check(up.floorGaps.SequenceEqual(low.CeilingGaps()),"matching floor cutout");
        }
        var skew=rect.MoveCorner(end.end,6500,9000);
        Flight(skew,8000,850,8000,4600);
        Reject(()=>Flight(skew,9300,850,9300,5200));
        var bow=rect.Bend(end.id,-3500);
        Flight(bow,12600,2600,12600,6400);
        Reject(()=>Flight(bow,14500,1500,14500,6200));
        Flight(rect.Bend(end.id,2800),4800,3400,4800,7600);
        var wing=rect.Bend(end.id,-1300).DrawSegment(3500,0,3500,4500).DrawSegment(3500,4500,0,4500);
        Flight(wing,7200,1100,7200,5100);
        Flight(wing,1200,7000,5900,7000);
        Reject(()=>Flight(wing,1200,2700,5900,2700));
    }

    static void Architecture()
    {
        var original=Layout.Sample();
        var d=original.openings.Single();
        var casing=Fixture.Make(FixtureKind.Door,1);
        casing.anchor=d.id;
        var fitted=original.SetFixture(casing);
        Check(original.fixtures.Count==0 && fitted.fixtures.Count==1,"immutable fixture insertion");
        Check(fitted.Push(d.wall,400).PortalAt(d.id).line==5400,"shared wall carries frame");
        Check(fitted.RemoveFixture(fitted.fixtures.Single().id).openings.Count==1,"unfit keeps doorway");
        Check(fitted.CloseDoor(d.id).fixtures.Count==0,"closed doorway removes frame");
        Reject(()=>fitted.Door(d.wall,2000,150,2100,d.id));
        casing.style=2;
        Check(fitted.SetFixture(casing).fixtures.Single().style==2,"one frame per opening");
        var trim=Fixture.Make(FixtureKind.Skirt);
        trim.anchor=fitted.rooms.First().id;
        var finished=fitted.SetFixture(trim);
        var spans=finished.Skirting(trim).Where(s=>s.wall.id==d.wall).ToArray();
        Check(spans.Length==2 && spans[0].b==1500 && spans[1].a==2500,"trim stops each side of door");
        var wall=finished.walls.Single(w=>w.line==0 && !w.vertical && w.a==0);
        var window=Fixture.Make(FixtureKind.Window,2);
        var framed=finished.PlaceFrame(window,wall.id,3200,1200,1300,850);
        var c=framed.cuts.Single();
        Conflict(c.id,()=>framed.DivideWall(wall.id,3200,3200));
        Conflict(d.id,()=>fitted.DivideWall(d.wall,2000,2000));
        Check(framed.fixtures.Last().anchor==c.id && c.bottom==850 && c.top==2150,"window installs with opening");
        Check(framed.Skirting(trim).Count(s=>s.wall.id==wall.id)==1,"skirting intact below window");
        Check(framed.RemoveCut(c.id).fixtures.Count==2,"fill removes only attached frame");
        Check(framed.RemoveWall(wall.id).fixtures.All(f=>f.anchor!=c.id),"wall delete prunes window");
        Conflict(c.id,()=>framed.PlaceFrame(window,wall.id,3300,800,1100,880));
        Reject(()=>framed.PlaceFrame(window,wall.id,1000,900,2400,700));
        var recess=c;recess.depth=30;
        Reject(()=>framed.SetCut(recess));
        var small=c;small.right=small.left+150;
        Reject(()=>framed.SetCut(small));
        var full=c;full.bottom=0;
        var floorWindow=framed.SetCut(full);
        Check(floorWindow.Skirting(trim).Count(s=>s.wall.id==wall.id)==2,"floor window interrupts skirting");
        casing.anchor=c.id;
        Reject(()=>framed.SetFixture(casing));
        Reject(()=>floorWindow.SetFixture(casing).SetCut(c));
        var stairs=Fixture.Make(FixtureKind.Stairs,3);
        stairs.endX=600;
        Reject(()=>original.SetFixture(stairs));
        stairs.endX=1350;
        Check(original.SetFixture(stairs).fixtures.Single().Steps==16,"automatic stair count");
        stairs.count=5;
        Reject(()=>original.SetFixture(stairs));
        var roof=Fixture.Make(FixtureKind.Roof,4);
        Reject(()=>original.SetFixture(roof));
        roof.endX=5000;roof.endZ=4000;
        Check(original.SetFixture(roof).fixtures.Single().style==4,"roof");
        var skinny=Fixture.Make(FixtureKind.Roof,2);
        skinny.x=3500;skinny.endX=4500;skinny.endZ=4000;
        var roofPlan=original.SetFixture(skinny);
        var prior=roofPlan.fixtures.Single();
        Check(prior.RidgeAlongZ,"long roof axis");
        var roofFit=roofPlan.FitRoof(prior);
        var whole=roofFit.fixtures.Single();
        Check(whole.x==0 && whole.z==0 && whole.endX==8000 && whole.endZ==4000 && whole.RidgeAlongZ,"fit without rotation");
        Check(roofPlan.fixtures.Single().x==3500 && Shape(roofFit)==Shape(original),"roof edits isolated");
        whole.reverse=true;
        Check(!roofFit.SetFixture(whole).fixtures.Single().RidgeAlongZ,"rotate ridge");
        var wide=framed.ResizePortal(framed.fixtures.Last(),2200,3800,700,2340);
        Check(wide.cuts.Single().Width==1600 && wide.cuts.Single().bottom==700,"reshape cut through window");
        var doorFit=fitted.ResizePortal(fitted.fixtures.Single(),1400,2501,0,2100);
        Check(doorFit.PortalAt(d.id).left==1400 && doorFit.PortalAt(d.id).right==2501,"odd width keeps fixed edge");
        Reject(()=>fitted.ResizePortal(fitted.fixtures.Single(),1400,2501,100,2100));
        Reject(()=>framed.ResizePortal(framed.fixtures.Last(),3200,3270,700,2200));
        var second=framed.PlaceFrame(window,wall.id,1000,1000,1300,850);
        Reject(()=>second.ResizePortal(framed.fixtures.Last(),1200,3800,700,2200));
        Reject(()=>original.SetFixture(Fixture.Make(FixtureKind.Column,3)));
        var street=framed.SetFixture(Fixture.Make(FixtureKind.Column)).SetFixture(roof);
        Check(street.fixtures.All(v=>!v.Dressed),"old plans retain original appearance");
        foreach(Craft family in Enum.GetValues(typeof(Craft)))
        {
            var styled=street.DressBuilding(family);
            Check(styled!=street && street.fixtures.All(v=>!v.Dressed),"immutable wardrobe");
            Check(styled.fixtures.All(v=>v.craft==(v.CanDress?family:Craft.Original)),"dress supported categories only");
            Check(styled.openings.SequenceEqual(street.openings) && styled.cuts.SequenceEqual(street.cuts)
                && styled.walls.SequenceEqual(street.walls),"unchanged wall and aperture data");
            Check(styled.fixtures.Select(v=>v.style).SequenceEqual(street.fixtures.Select(v=>v.style)),"profiles survive");
            var door=styled.fixtures.First();
            door.shut=true;
            var closed=styled.SetFixture(door);
            Check(closed.fixtures.First().DoorClosed==(family!=Craft.Original),"only dressed leaves shut");
            Check(!closed.DressBuilding(Craft.Original).fixtures.First().shut,"legacy open door after reset");
            Check(closed.Push(d.wall,400).fixtures.First().Equals(door),"moving a wall retains craft");
        }
        Reject(()=>street.DressBuilding((Craft)99));
        var malformed=Fixture.Make(FixtureKind.Column);
        malformed.craft=(Craft)77;
        Reject(()=>street.SetFixture(malformed));
        Check(original.fixtures.Count==0,"no leaked edits");
    }

    static void RoofAndBrush()
    {
        foreach(FixtureKind k in Enum.GetValues(typeof(FixtureKind)))
            Check(Fixture.Make(k).CanDress,"missing finish choice for "+k);
        var top=Fixture.Make(FixtureKind.Roof,3);top.craft=Craft.Jiangnan;
        Check(top.AutoRoofDetail,"pitched Jiangnan roof adapts by default");
        var mode=Fixture.Make(FixtureKind.Roof,0);mode.craft=Craft.Kyoto;
        Check(!mode.AutoRoofDetail,"flat roof has a single mesh");
        mode.style=3;mode.plain=true;
        Check(!mode.AutoRoofDetail,"light roof does not duplicate its mesh");
        mode.plain=false;mode.fixedRoofDetail=true;
        Check(!mode.AutoRoofDetail,"lock near roof detail");
        mode.fixedRoofDetail=false;
        Check(mode.AutoRoofDetail,"resume auto detail on Kyoto roof");
        Reject(()=>new Layout().FitRoof(top));
        var p=Layout.Sample().FitRoof(top);
        var roof=p.fixtures.Single();
        Check(roof.roofScope<0 && p.RoofBays(roof).Count==1,"no ridge at partition");
        int room=p.rooms.First().id;
        var one=p.FitRoof(roof,room);
        Check(one.fixtures.Single().roofScope==room && one.RoofBays(one.fixtures.Single()).Single().x1==5000,"one room");
        var pushed=one.Push(p.openings.Single().wall,400);
        Check(pushed.fixtures.Single().endX==5400 && p.fixtures.Single().endX==8000,"room roof follows shared wall");
        var plan=new Layout().Add(0,0,7900,4000).Add(0,4000,3800,7710).FitRoof(top);
        var bays=plan.RoofBays(plan.fixtures.Single());
        Check(bays.Count==2 && bays.Sum(b=>b.Area)==plan.Floors.Sum(b=>b.Area) &&
            !bays.Any(b=>b.x1>3800 && b.z1>4000),"uncovered L notch");
        var sep=plan.Add(9500,0,12500,4000);
        Check(sep.RoofBays(sep.fixtures.Single()).All(b=>b.x1<=7900 || b.x0>=9500),"no bridge over street");
        var f=plan.fixtures.Single();f.height+=600;
        var high=plan.SetFixture(f);
        Check(high.fixtures.Single().roofScope<0,"ridge edits preserve binding");
        f.x-=100;
        int far=plan.walls.Single(w=>w.vertical && w.line==7900).id;
        var shifted=plan.SetFixture(f).Push(far,500);
        Check(shifted.fixtures.Single().roofScope==0 && shifted.fixtures.Single().endX==7900,"manual edits detach");
        var bound=shifted.FitRoof(shifted.fixtures.Single()).fixtures.Single();
        Check(bound.endX==8400 && bound.height==f.height && bound.elevation==Layout.Height+100,"reattach keeps height");
        var tee=plan.Split(true,1900,4000,7710);
        var skirt=Fixture.Make(FixtureKind.Skirt,1);skirt.anchor=tee.rooms.First(r=>r.z0==0).id;
        var spans=tee.Skirting(skirt).Where(s=>!s.wall.vertical && s.wall.line==4000).OrderBy(s=>s.a).ToList();
        Check(spans.Count==3 && spans[0].b==1900 && spans[1].a==1900 && spans[1].b==3800 && spans[2].a==3800,
            "continuous skirting behind two T junctions");
        var post=Fixture.Make(FixtureKind.Column);
        post.x=150;post.z=-1200;
        var porch=new Layout().Add(0,0,6000,4000).FitRoof(top).SetFixture(post);
        post.x=5850;porch=porch.SetFixture(post);
        var timber=Fixture.Make(FixtureKind.Beam);
        timber.x=150;timber.endX=5850;timber.z=timber.endZ=-1200;
        porch=porch.SetFixture(timber).Box(0,-1200,3000,0,150,-150);
        Check(!porch.Porches().Any() && porch.fixtures[0].z==0,"no roof over incomplete porch");
        var wholeDeck=porch.Box(3000,-1200,6000,-450,150,-150).Box(3000,-450,6000,0,150,-150);
        Check(wholeDeck.Porches().Count()==1 && wholeDeck.fixtures[0].z==-1200 &&
            wholeDeck.RoofBays(wholeDeck.fixtures[0]).Count==1,"default beam with tiled porch");
        Check(wholeDeck.RemoveFixture(wholeDeck.fixtures[1].id).fixtures[0].z==0,"unsupported beam");
        var first=new Layout();
        foreach(int axis in new[]{0,1,2})
        foreach(bool pos in new[]{false,true})
        {
            var q=first.OnFace(axis,pos,500,2300,950,1100,150,430);
            var box=q.solids.Single();
            Check(box.Min(axis)==(pos?500:70) && box.Max(axis)==(pos?930:500) && !box.painted,"signed face");
            Check(box.Min(axis==0?2:0)==1100 && box.Max(axis==1?2:1)==950,"local axes");
        }
        var cells=Enumerable.Range(0,9).Select(k=>Layout.FaceBox(1,true,0,k*500,0,(k+1)*500,500,500)).ToArray();
        var stroke=first.PaintBoxes(cells.Concat(cells.Reverse()));
        Check(first.solids.Count==0 && stroke.solids.Count==9 && stroke.solids.All(b=>b.painted) &&
            stroke.solids.Select(b=>b.source).Distinct().Count()==9,"deduplicate stroke");
        Check(stroke.PaintBoxes(cells)==stroke,"no-op occupied cells");
        int id=stroke.solids[0].source;
        Check(!stroke.Face(id,1,true,100,false).Solid(id).painted && stroke.Solid(id).painted,"protect reshaped brush cell");
        var invalid=cells[2];invalid.z1=invalid.z0;
        Reject(()=>first.PaintBoxes(new[]{cells[0],invalid}));
        Check(first.solids.Count==0,"invalid brush rollback");
        Reject(()=>first.OnFace(0,false,0,0,0,200,100,0));
        var below=first.Box(0,0,2000,3000,1300,-100);
        Reject(()=>below.RoomFromBox(below.solids.Single().source));
        var roomBox=first.Box(0,0,2000,3000,1300);
        int selected=roomBox.solids.Single().source;
        var cut=roomBox.SetCut(new Cutout{host=selected,axis=2,positive=true,left=100,right=900,bottom=100,top=1100});
        Reject(()=>cut.RoomFromBox(selected));
        var converted=roomBox.RoomFromBox(selected);
        Check(roomBox.solids.Count==1 && converted.rooms.Count==1 && converted.solids.Count==0 &&
            converted.walls.Count==4 && converted.rooms[0].Area==6000000,"box to room");
        var added=converted.FitRoof(top).Box(2000+Layout.Half,0,5000,3000,2000);
        var shared=added.RoomFromBox(added.solids.Single().source);
        Check(shared.rooms.Count==2 && shared.walls.Count(w=>w.Shared)==1 &&
            shared.fixtures.Single().endX==5000,"box flush with visible wall shares wall and extends roof");
    }

    static void Solids(Layout p)
    {
        var blocks = Block.Build(p).ToArray();
        for(int i=0;i<blocks.Length;i++)
        for(int j=0;j<i;j++)
        {
            var a=blocks[i]; var b=blocks[j];
            Check(a.x1<=b.x0 || b.x1<=a.x0 || a.z1<=b.z0 || b.z1<=a.z0 ||
                a.y1<=b.y0 || b.y1<=a.y0, "Solid overlap");
        }
        Check(p.corners.Select(c=>c.id).Distinct().Count()==p.corners.Count,"Corner ids");
        Check(p.walls.Select(w=>w.id).Distinct().Count()==p.walls.Count,"Wall ids");
    }

    static void ProfileRegression()
    {
        int[] loop={0,0,10000,0,10000,5000,5000,5000,5000,10000,0,10000};
        Layout.CheckLoop(loop);
        Reject(()=>Layout.CheckLoop(new[]{0,0,10000,10000,0,10000,10000,0}));
        var p=new Layout().Box(0,0,3000,2000,2500);
        int id=p.solids.Single().source;
        var q=p.ShapeBox(id,Form.Polygon,35,0,loop);
        Check(q.solids.Single().Shaped && !p.solids.Single().Shaped,"shape immutable");
        Reject(()=>q.RoomFromBox(id));
        var cut=new Cutout{host=id,axis=2,left=100,right=2000,bottom=0,top=2100,shape=Aperture.Arch};
        Reject(()=>q.SetCut(cut));
        q=p.SetCut(cut);
        Check(Block.Build(q).Count(b=>b.kind==Part.Infill)==1,"rounded cut patch");
        Reject(()=>q.ShapeBox(id,Form.Cylinder,0,0));
        Reject(()=>q.PortalAt(q.cuts.Single().id));
        Reject(()=>q.SetCut(new Cutout{host=id,axis=1,left=1000,right=2500,bottom=0,top=600}));
    }

    static long Area(Block b)
    {
        if(!b.Shaped)return (long)(b.x1-b.x0)*(b.z1-b.z0);
        long twice=0;
        for(int i=0;i<b.path.Length;i+=2)
        {
            int j=(i+2)%b.path.Length;
            twice+=(long)b.path[i]*b.path[j+1]-(long)b.path[j]*b.path[i+1];
        }
        return twice/2;
    }

    static void StairCutChecks()
    {
        var house=new Layout().Add(-9000,-9000,0,9000).Add(0,-9000,9000,9000);
        var area=house.Floors.Sum(r=>r.Area);
        foreach(int style in new[]{0,1,2,3})
        foreach(bool mirror in new[]{false,true})
        foreach(int angle in new[]{0,1,15,30,45,78,89,90,125,168,190,270,304})
        {
            var f=Fixture.Make(FixtureKind.Stairs,style);
            f.reverse=mirror;f.x=-900;f.z=320;
            int run=style==3?1750:3050;
            f.endX=f.x+(int)Math.Round(run*Math.Cos(angle*Math.PI/180));
            f.endZ=f.z+(int)Math.Round(run*Math.Sin(angle*Math.PI/180));
            var lower=house.SetFixture(f).Stack(out var upper);
            var holes=lower.CeilingGaps().ToArray();
            Check(holes.SequenceEqual(upper.floorGaps),"same opening upstairs");
            var slabs=Block.Build(upper).Where(b=>b.kind==Part.Floor).ToArray();
            Check(slabs.All(b=>Area(b)>0),"positive slab winding");
            long floor=slabs.Sum(Area),ceiling=Block.Build(lower).Where(b=>b.kind==Part.Ceiling).Sum(Area);
            Check(floor==ceiling,"both cut faces match");
            Check(Math.Abs(area-floor-holes.Sum(h=>h.Area))<25000,$"slab area {style} {angle} {mirror}: {area-floor} vs {holes.Sum(h=>h.Area)}");
            var start=upper.WalkStart();
            Check(start.Area>0,"walk start has usable floor");
            if(style==0)Check(Math.Abs(area-floor-1190L*run)<22000,"straight footprint");
            if(style==1)Check(area-floor<9600000,"L stair preserves inside corner");
            if(style==3)Check(area-floor<11000000,"spiral preserves corners");
            var atrium=lower.Void(-800,-230,1800,650);
            long open=Block.Build(upper.LinkFloor(atrium)).Where(b=>b.kind==Part.Floor).Sum(Area);
            Check(open<=floor+25000 && open>=floor-2600L*880-25000,"overlap only cut once");
        }
        var entry=Fixture.Make(FixtureKind.Stairs,1);
        entry.x=-3100;entry.endX=-100;entry.z=entry.endZ=2100;
        var linked=house.SetFixture(entry).Stack(out var second);
        bool Solid(int x,int z)=>Block.Build(second).Any(b=>b.kind==Part.Floor &&
            x>b.x0 && x<b.x1 && z>b.z0 && z<b.z1);
        Check(Solid(-2150,-400) && !Solid(-2150,2100) && !Solid(450,-400),"L corner, flight, turn");
        Check(Solid(450,-1451) && !Solid(450,-1449),"L exit flush");
        entry=linked.fixtures.Single();entry.independent=true;
        Check(!linked.SetFixture(entry).CeilingGaps().Any(),"independent stairs leave slab intact");
    }

    static void StoreyRegression()
    {
        StairCutChecks();
        var p=new Layout().Add(0,0,8000,7000).FitRoof(Fixture.Make(FixtureKind.Roof,3));
        var f=Fixture.Make(FixtureKind.Stairs); f.x=1000;f.endX=5000;f.z=f.endZ=2500;
        var main=p.walls.Single(w=>w.vertical && w.line==0);
        var resized=p.ResizeRoom(main.id,main.plus,4440);
        Check(resized.TryClearSpan(main.id,resized.rooms[0].id,out int size) && size==4440,"room clear dimensions");
        var lower=p.Box(0,0,8000,7000,500,-500).SetFixture(f).Stack(out var upper);
        Check(upper.solids.Count==0 && lower.solids.Count==1,"plinth stays outside upper stairwell");
        Check(lower.fixtures.Single().height==Layout.StoreyRise && upper.fixtures.Single().kind==FixtureKind.Roof,"stairs connect and roof promoted");
        bool Covered(Layout l,Part part,int x,int z)=>Block.Build(l).Any(b=>b.kind==part && x>=b.x0 && x<b.x1 && z>=b.z0 && z<b.z1);
        Check(!Covered(lower,Part.Ceiling,4900,2500) && !Covered(upper,Part.Floor,4900,2500) &&
            Covered(upper,Part.Floor,5001,2500),"stair headroom and exit");
        var open=upper.LinkFloor(lower.Void(2700,3000,6000,4700));
        var spawn=open.WalkStart();
        Check(Covered(open,Part.Floor,(spawn.x0+spawn.x1)/2,(spawn.z0+spawn.z1)/2),"spawn avoids stair and atrium");
        lower=lower.Void(5500,1000,7300,4000);
        Check(!Covered(upper.LinkFloor(lower),Part.Floor,6000,2500),"atrium opens");
        lower=lower.FillVoid(lower.voids[0].id).RemoveFixture(lower.fixtures[0].id);
        Check(Covered(upper.LinkFloor(lower),Part.Floor,4900,2500) && !lower.CeilingGaps().Any(),"gaps close");
    }

    static void FinishRegression()
    {
        var p=Layout.Sample();
        var wall=p.walls.Single(w=>w.Shared);
        p=p.Decorate(new Finish{room=wall.minus,part=Part.Wall,material="Oak",repeat=500})
            .Decorate(new Finish{wall=wall.id,side=1,part=Part.Wall,material="Jade",repeat=600})
            .Decorate(new Finish{room=wall.plus,part=Part.Ceiling,material="Oak",repeat=800,drop=250});
        var moved=p.Push(wall.id,300);
        Check(moved.FinishAt(Part.Wall,wall.id,-1).material=="Oak" &&
            moved.FinishAt(Part.Wall,wall.id,1).material=="Jade","two sides persist");
        Check(Block.Build(moved).Any(b=>b.kind==Part.Ceiling && b.y0==2550),"ceiling drop");
        var divided=moved.Split(false,1000,5300,8000);
        Check(divided.finishes.Count(f=>f.wall!=0)==2,"split keeps both wall finishes");
    }

    static void SelectionRegression()
    {
        var q=new Layout().Box(0,0,1000,1000,500).Box(1000,0,2000,1000,500);
        var ids=q.solids.Select(b=>b.source).ToArray();
        q=q.SetCut(new Cutout{host=ids[0],axis=1,positive=true,left=500,right=1500,bottom=100,top=900});
        var twin=q.ShiftSet(ids,0,1000,true,out var fresh);
        Check(fresh.Length==2 && twin.cuts.Last().targets.All(t=>fresh.Contains(t)) &&
              twin.cuts.Last().bottom==1100 && q.solids.Count==2,"clone shared cut");
        Reject(()=>twin.ShiftSet(fresh,0,-1000,false,out _));
        var moved=twin.ShiftSet(fresh,1000,0,false,out _);
        Check(moved.cuts.Last().left==1500 && moved.solids.Count==4,"move set over self");
        Reject(()=>q.ShiftSet(ids.Take(1),0,3000,true,out _));
        var p=new Layout().Add(0,0,6000,4000);
        int w=p.walls.First(v=>!v.vertical).id;
        p=p.PlaceFrame(Fixture.Make(FixtureKind.Window),w,1200,1000,900,700)
           .PlaceFrame(Fixture.Make(FixtureKind.Door),w,2600,900,2300,0);
        var set=p.fixtures.Select(f=>f.id).ToArray();
        var rep=p.ShiftSet(set,2800,0,true,out var copies);
        Check(rep.fixtures.Count==4 && rep.openings.Last().height==2300 && copies.Length==2 &&
              rep.cuts.Last().left==3500,"copy doors and windows with hosts");
        Reject(()=>p.ShiftSet(set,500,0,true,out _));
        Reject(()=>p.ShiftSet(set,0,100,true,out _));
        Check(new Layout().Box(0,0,500,500,500).SizeBox(1,1011,1200,800).solids[0].x1==1011,"exact dimensions");
    }

    static void EditingRegression()
    {
        var p=new Layout().Add(0,0,8000,4000).Split(true,2000,0,4000);
        var shared=p.walls.Single(w=>w.Shared);
        int a=shared.minus,b=shared.plus;
        var skirt=Fixture.Make(FixtureKind.Skirt,1);skirt.anchor=a;
        p=p.SetFixture(skirt).FitRoof(Fixture.Make(FixtureKind.Roof,3),b);
        var moved=p.Push(shared.id,3000);
        Check(moved.rooms.Single(r=>r.x0==0).id==a && moved.fixtures.Count==2 &&
            moved.fixtures.Last().x==5000,"one long push keeps both room owners");
        Check(p.Push(shared.id,1500).Push(shared.id,1500).rooms.SequenceEqual(moved.rooms),"drag distance independence");
        var outer=p.walls.Single(w=>w.vertical && w.line==0);
        var back=p.RemoveWall(outer.id).Split(true,0,0,4000);
        Check(back.rooms.Single(r=>r.x0==0).id==a && back.fixtures.Any(f=>f.anchor==a),"restore skirting after enclosure");
        var q=new Layout().Add(0,0,8000,4000);
        int room=q.rooms.Single().id;
        q=q.FitRoof(Fixture.Make(FixtureKind.Roof,3),room);
        var split=q.Split(true,1000,0,4000);
        Check(split.fixtures.Single().x==1000,"largest child keeps room roof");
        var repaired=q.RemoveWall(q.walls.First(w=>w.vertical && w.line==0).id).Split(true,0,0,4000);
        Check(repaired.fixtures.Single().roofScope==room,"reclosed roof");
        int wall=q.walls.First(w=>!w.vertical).id;
        var win=Fixture.Make(FixtureKind.Window,2);
        q=q.PlaceFrame(win,wall,2000,1400,1200,800).PlaceFrame(win,wall,4200,1400,1200,800);
        var c=q.cuts.Last(); c.Offset(-2200,0);
        Reject(()=>q.SetCut(c));
        Reject(()=>q.ResizePortal(q.fixtures.Last(),1300,2700,800,2000));
        var panel=new Layout().Box(0,0,4000,200,2800);
        var first=new Cutout{host=panel.solids[0].source,axis=2,left=300,right=1500,bottom=600,top=1900};
        panel=panel.SetCut(first);
        var second=first;second.Offset(600,0);
        win.anchor=panel.cuts[0].id;
        Reject(()=>panel.SetFixture(win).SetCut(second));
        var overlapped=panel.SetCut(second);
        Reject(()=>overlapped.SetFixture(win));
    }

    static void FurnitureRegression()
    {
        var p=new Layout().Add(0,0,8000,6000);
        var a=new Furnishing{model="writing",x=2350,z=1300,scale=1000};
        var top=new Furnishing{model="tea",x=2350,z=1300,y=833,scale=1000};
        var q=p.Furnish(new[]{a,top});
        Check(p.decor.Count==0 && q.decor.Count==2,"place module atomically");
        Reject(()=>q.Furnish(new[]{a}));
        var ids=q.decor.Select(x=>x.id).ToArray();
        var moved=q.ShiftSet(ids,1800,1000,false,out var same);
        Check(same.SequenceEqual(ids) && moved.decor.Last().y==833 && moved.decor.Last().z==2300,"table setting travels together");
        var both=q.ShiftSet(ids,3000,0,true,out var more);
        Check(both.decor.Count==4 && !ids.Intersect(more).Any(),"fresh group identities");
        var cut=both.ClearFurniture(more);
        Check(cut.decor.SequenceEqual(q.decor),"remove furniture");
        var rot=a.Placed(0,20,0,90,2000);
        Check(rot.x==2600 && rot.z==-4700 && rot.scale==2000 && rot.y==20,"rotate group");
        var lower=q.Stack(out var upper);
        Check(lower.decor.Count==2 && upper.decor.Count==0,"furniture stays on original floor");
        upper=upper.LinkFloor(lower.Void(900,600,3600,2400));
        Reject(()=>upper.Furnish(new[]{a}));
        Check(q.Push(q.walls[0].id,200).decor.Count==2,"wall rebuild preserves furniture");
    }

    static void WallSegments()
    {
        var baseRoom=new Layout().Add(0,0,6000,9300);
        var edge=baseRoom.walls.Single(s=>s.vertical && s.line==0);
        var wallCoat=new Finish{part=Part.Wall,wall=edge.id,side=1,repeat=1000,material="Oak"};
        var single=baseRoom.DivideWall(edge.id,5000,5000);
        Check(single.walls.Count==5 && single.rooms.Single().Area==55800000,"one explicit cut");
        Check(Shape(single.JoinWall(edge.id))==Shape(baseRoom),"join manual break");
        var plan=baseRoom.Decorate(wallCoat,false).Door(edge.id,1500,900);
        var glass=new Cutout{wall=true,host=edge.id,axis=0,left=4300,right=5500,bottom=900,top=2100};
        plan=plan.SetCut(glass);
        var win=Fixture.Make(FixtureKind.Window,2);win.anchor=plan.cuts.Single().id;
        plan=plan.SetFixture(win);
        Reject(()=>plan.DivideWall(edge.id,1500,1500));
        Reject(()=>plan.DivideWall(edge.id,4260,6560));
        Reject(()=>plan.DivideWall(edge.id,4000,4060));
        Reject(()=>plan.DivideWall(edge.id,30,8000));
        var divided=plan.DivideWall(edge.id,6500,3000);
        Check(divided.rooms.Single().id==plan.rooms.Single().id && divided.walls.Count==6,"split by dragging");
        var mid=divided.GetWall(divided.cuts.Single().host);
        Check(mid.a==3000 && mid.b==6500 && divided.FinishAt(Part.Wall,mid.id,1).material=="Oak","rehost window, finish");
        Check(divided.openings.Single().wall==edge.id && divided.openings.Single().offset==1500,"door intact");
        Check(Shape(divided.JoinWall(mid.id))==Shape(plan),"join both sides");
        var alcove=divided.Push(mid.id,-1250);
        Check(alcove.rooms.Single().Area==55800000+3500*1250 && alcove.PortalAt(win.anchor).line==-1250,"pulled bay");
        Check(alcove.walls.Count(w=>w.vertical && w.line==0)==2 && alcove.walls.Count==8,"neighbours fixed");
        Solids(alcove);
        Check(Shape(alcove.Push(mid.id,1250))==Shape(divided),"return and preserve split");
        var notch=alcove.Push(mid.id,1850);
        Check(notch.rooms.Single().Area==55800000-3500*600,"reverse a step through flush");
        Check(Shape(notch.Push(mid.id,-1850))==Shape(alcove),"step reversible");
        var extra=alcove.Split(true,0,3000,6500);
        Check(extra.rooms.Count==2 && extra.walls.Any(w=>w.Shared && w.line==0),"keep partition");
        foreach(bool vertical in new[]{true,false})
        foreach(int sign in new[]{1,-1})
        {
            // Three abutting rooms, the middle facade starts recessed by 1 m.
            Layout Room(Layout p,int start,int inset)=>vertical?
                p.Add(sign*inset,start,sign*5400,start+6000):p.Add(start,sign*inset,start+6000,sign*5400);
            var row=Room(Room(Room(new Layout(),0,0),6000,1000),12000,0);
            var front=row.walls.Single(s=>s.vertical==vertical && s.line==sign*1000);
            var opening=new Cutout{wall=true,host=front.id,axis=vertical?0:2,left=7400,right=10600,bottom=900,top=2300};
            row=row.SetCut(opening);var frame=Fixture.Make(FixtureKind.Window,1);
            frame.anchor=row.cuts.Single().id;row=row.SetFixture(frame);
            var side=row.walls.First(s=>s.Shared);
            row=row.Door(side.id,sign*3400,900);
            int door=row.openings.Single().id;
            Check(row.SnapWallDelta(front.id,-sign*900)==-sign*1000 && row.SnapWallDelta(front.id,-sign*1100)==-sign*1000,"flush magnet");
            var past=row.Push(front.id,-sign*2000);
            Check(past.rooms.Count==3 && past.PortalAt(frame.anchor).line==-sign*1000,"recess crossed");
            Check(past.PortalAt(door).left==row.PortalAt(door).left,"side door fixed");
            Check(past.rooms.Count(r=>r.Area==32400000)==2 && past.rooms.Single(r=>r.Area!=32400000).Area==38400000,"only centre room changed");
            Check(Shape(past)==Shape(row.Push(front.id,-sign*1000).Push(front.id,-sign*1000)),"one drag or two");
            Check(Shape(past.Push(front.id,sign*2000))==Shape(row),"recess roundtrip");
            var shortSide=row.walls.First(s=>s.vertical!=vertical && s.Length==1000);
            Reject(()=>row.Door(shortSide.id,sign*500,600).Push(front.id,-sign*1800));
            Solids(past);
        }
    }

    static void DuplexRegression()
    {
        var house=new Layout().Add(0,0,13000,9000);
        var front=house.walls.Single(w=>!w.vertical && w.line==0);
        var door=Fixture.Make(FixtureKind.Door,2);
        var window=Fixture.Make(FixtureKind.Window,3);
        house=house.PlaceFrame(door,front.id,6350,1500,2100,0)
            .PlaceFrame(window,front.id,1800,1600,2200,0).Door(front.id,10000,900,2000);
        var stair=Fixture.Make(FixtureKind.Stairs);
        stair.x=1300;stair.z=stair.endZ=8000;stair.endX=5800;
        var ground=house.SetFixture(stair).Stack(out var upper);
        Check(upper.openings.Count==0 && upper.fixtures.Single().kind==FixtureKind.Window &&
            upper.cuts.Count==1 && ground.openings.Count==2,"upstairs has no exterior door, keep floor length window");
        Layout.Sample().Stack(out var inside);
        Check(inside.openings.Count==1,"keep interior opening");
        stair=ground.fixtures.Last();stair.endZ=12500;stair.endX=1300;
        Reject(()=>ground.SetFixture(stair));
        stair.id=0;
        Reject(()=>house.SetFixture(stair).Stack(out _));
        stair.independent=true;
        Check(!house.SetFixture(stair).Stack(out _).CeilingGaps().Any(),"allow independent outdoor stair");
        var column=Fixture.Make(FixtureKind.Column);column.x=column.z=-100;
        var first=house.SetFixture(column);
        Reject(()=>first.SetFixture(column));
        column.elevation=-2800;
        Check(first.SetFixture(column).fixtures.Count==first.fixtures.Count+1,"allow stacked supports");
        var beam=Fixture.Make(FixtureKind.Beam);beam.x=1200;beam.endX=4500;
        var supported=house.SetFixture(beam);beam.x=4500;beam.endX=1200;
        Reject(()=>supported.SetFixture(beam));
        Check(Block.Build(ground).Any(b=>b.kind==Part.Wall && b.y1==Layout.StoreyRise && b.source==front.id),
            "close outer storey edge");
        ground.CheckStairLinks(upper);
        Reject(()=>ground.CheckStairLinks(upper.Split(true,3500,0,9000)));
        Reject(()=>ground.CheckStairLinks(upper.Push(upper.walls.Single(w=>!w.vertical && w.line==9000).id,-2000)));
        Reject(()=>ground.Void(5800,7600,7000,8500).CheckStairLinks(upper));
        var narrow=ground.fixtures.Last();narrow.endX=12800;
        Reject(()=>ground.SetFixture(narrow).CheckStairLinks(upper));
        var overlap=upper.LinkFloor(ground.Void(2500,7800,3500,8800));
        Check(overlap.FloorArea(overlap.rooms.Single())==117000000-5355000-205000,"overlapping atrium counted once");
        var probe=new Furnishing{scale=1000,model="stool",x=3000,z=7300};
        upper.CheckSupport(probe);
        Reject(()=>upper.CheckSupport(probe,new[]{2800,7100,3200,7100,3200,7500,2800,7500}));
        var open=new Layout().Add(-9000,-9000,9000,9000);
        foreach(int style in new[]{0,1,2,3})foreach(bool reverse in new[]{false,true})
        for(int angle=0;angle<360;angle+=7)
        {
            var flight=Fixture.Make(FixtureKind.Stairs,style);flight.reverse=reverse;
            double dir=angle*Math.PI/180;int run=style==3?1500:3100;
            flight.endX=(int)Math.Round(Math.Cos(dir)*run);flight.endZ=(int)Math.Round(Math.Sin(dir)*run);
            var basePlan=open.SetFixture(flight).Stack(out var up);
            basePlan.CheckStairLinks(up);
            Check(up.FloorArea(up.rooms.Single())==Block.Build(up).Where(b=>b.kind==Part.Floor)
                .Sum(Area),"actual m2 after angled openings");
            if(style==3)
            {
                up.CheckSupport(new Furnishing{model="a",x=1410,z=1410,scale=1000});
                Reject(()=>up.CheckSupport(new Furnishing{model="b",x=340,z=700,scale=1000}));
            }
        }
    }

    static void CurvedPlan()
    {
        var box=new Layout().Add(0,0,9000,6500);
        int wall=box.walls.Single(w=>w.vertical && w.line==0).id;
        int room=box.rooms.Single().id;
        var c=box.Bend(wall,1500);
        var arc=c.GetWall(wall);
        Check(!box.HasShapes && c.HasShapes && c.rooms.Single().id==room,"non-destructive bow and stable room");
        Check(arc.At(.5).X==-1500 && c.rooms.Single().ContainsPoint(-1200,3250) &&
            !c.rooms.Single().ContainsPoint(-1200,300),"bulged room hit and outside");
        for(int i=0;i<=100;i++)Check(Math.Abs(arc.Project(arc.At(i*.01))-i*.01)<1e-6,"arc station");
        var b=c.Bend(wall,0);
        Check(!b.HasShapes && b.rooms.Single().Area==58500000,"straighten");
        var d=c.DivideWall(wall,2000,4500);
        Check(d.walls.Count==6 && d.rooms.Count==1,"split curved wall");
        var middle=d.walls.Single(w=>w.breakStart && w.breakEnd);
        var back=d.JoinWall(middle.id);
        Check(back.walls.Count==4 && Math.Abs(back.GetWall(middle.id).bow-1500)<2,"join two arc breaks");
        var moved=d.Push(middle.id,500);
        Check(moved.walls.Count==8 && moved.rooms.Single().Area>d.rooms.Single().Area,"push out part of an arc");
        var sideRoom=moved.KeepPartition(middle);
        Check(sideRoom.rooms.Count==2 && sideRoom.walls.Any(s=>s.bow!=0 && s.Shared),"retain arc inside new enclosure");
        for(int i=10;i<191;i++)
        {
            var touch=arc.At(i/200.0);
            var cut=c.DrawSegment(touch.X,touch.Z,9000,touch.Z);
            Check(cut.rooms.Count==2 && cut.walls.Count(s=>s.Shared)==1,"arc T snap "+i);
        }
        var junction=c.DrawSegment(-1500,3250,9000,3250);
        Check(junction.rooms.Count==2 && junction.walls.Count(w=>w.Shared)==1,"T on arc");
        var one=junction.RemoveWall(junction.walls.Single(w=>w.Shared).id);
        Check(one.rooms.Count==1 && Math.Abs(one.rooms.Single().Area-c.rooms.Single().Area)<5,"remove partition");
        var circle=new Layout().CircleRoom(1200,2000,2500);
        Check(circle.walls.Count==4 && Math.Abs(circle.rooms.Single().Area-Math.PI*2500*2500)<2,"circle from centre");
        Reject(()=>circle.CircleRoom(1200,2000,1000));
        var fillet=box.RoundCorner(arc.start,1000);
        Check(Math.Abs(fillet.rooms.Single().Area-(58500000-1000000+Math.PI*250000))<2,"true fillet area");
        Check(fillet.walls.Count==5 && fillet.walls.Single(w=>w.free).Steps>=18,"corner tangent arc");
        var offset=box.MoveCorner(arc.start,-700,1000);
        Check(offset.rooms.Count==1 && offset.walls.Count(w=>w.free)==2,"linked diagonal corner");
        var diag=box.DrawSegment(0,0,9000,6500);
        Check(diag.rooms.Count==2 && diag.rooms.Sum(r=>r.Area)==58500000,"diagonal cut");
        Check(diag.RemoveWall(diag.walls.Single(w=>w.Shared).id).rooms.Count==1,"diagonal merge");
        var tri=new Layout().DrawSegment(0,0,5000,500).DrawSegment(5000,500,3000,3500).DrawSegment(3000,3500,0,0);
        Check(tri.rooms.Single().Area==8000000,"closing a non-axis polygon");
        var concave=box.Bend(wall,-1700);
        Check(!concave.rooms.Single().ContainsPoint(1000,3000) && concave.rooms.Single().ContainsPoint(1000,800),"concave hit");
        var spawn=concave.WalkStart();
        Check(spawn.x1-spawn.x0>=700 && concave.rooms[0].ContainsPoint((spawn.x0+spawn.x1)/2,
            (spawn.z0+spawn.z1)/2),"inward wall safe walk start");
        var door=box.Door(wall,2000,1000);
        Check(door.Bend(wall,750).openings.Single().id==door.openings.Single().id,"door follows bend");
        Check(c.Door(wall,2000,1000).openings.Count==1,"door on arc");
        Reject(()=>c.Push(wall,-9800));
        var combo=c.Add(9000,0,12000,4000);
        Check(combo.rooms.Count==2 && combo.walls.Count(w=>w.Shared)==1,"attached rectangle in curved plan");
        var host=c.walls.First(w=>!w.vertical && !w.free);
        var withWindow=c.Door(host.id,1400,1000).PlaceFrame(Fixture.Make(FixtureKind.Window),
            host.id,5000,1200,1300,850);
        Check(withWindow.cuts.Count==1 && withWindow.openings.Count==1,"axial door and window coexist");
        var glazed=withWindow.DivideWall(host.id,3000,3000);
        var restored=glazed.JoinWall(host.id);
        Check(restored.openings.Count==1 && restored.cuts.Single().host==host.id && restored.fixtures.Count==1,
            "glass and door hosts survive split and join");
        var shaft=withWindow.Stack(out var upper);
        Check(upper.HasShapes && upper.rooms.Single().Area==shaft.rooms.Single().Area &&
            upper.walls.Single(t=>t.free).bow==arc.bow,"second floor retains curved boundary");
        var marked=c.Decorate(new Finish{room=room,part=Part.Floor,material="Oak",repeat=1000});
        var open=marked.RemoveWall(host.id);
        var closed=open.DrawSegment(host.P.X,host.P.Z,host.Q.X,host.Q.Z);
        Check(closed.rooms.Single().id==room && closed.finishes.Count==1,"temporarily opened room resumes floor finish");
        foreach(var p in new[]{c,d,back,moved,junction,one,circle,fillet,offset,diag,tri,concave,combo,withWindow})
        {
            var all=Block.Build(p).ToList();
            Check(all.Count(k=>k.kind==Part.Floor)==p.rooms.Count && all.All(k=>k.x1>k.x0 && k.z1>k.z0),"valid mesh bounds");
            Check(all.Where(k=>k.kind==Part.Floor).All(k=>k.Shaped),"no rectangular floor leaks");
            foreach(var k in all.Where(k=>k.Shaped))
            {
                long area=0;
                for(int i=0;i<k.path.Length;i+=2)
                {
                    int j=(i+2)%k.path.Length;
                    area+=(long)k.path[i]*k.path[j+1]-(long)k.path[j]*k.path[i+1];
                }
                Check(area!=0,"no empty wall bands");
            }
        }
    }

    static void CurvedArchitecture()
    {
        var room=new Layout().Add(1000,2000,11000,8600);
        int side=room.walls.Single(w=>w.vertical && w.line==1000).id;
        var roof=Fixture.Make(FixtureKind.Roof,0);
        var glass=Fixture.Make(FixtureKind.Window,3);
        var door=Fixture.Make(FixtureKind.Door,1);
        var trim=Fixture.Make(FixtureKind.Skirt,1);trim.anchor=room.rooms.Single().id;
        var p=room.Bend(side,1800);
        int middle=p.GetWall(side).Length/2;
        p=p.PlaceFrame(glass,side,middle,6600,2400,0).SetFixture(trim).FitRoof(roof);
        var f=p.fixtures.First();var cut=p.PortalAt(f.anchor);
        Check(cut.path.id==side && cut.bottom==0 && cut.right-cut.left==6600,"full height along arc");
        var jambs=p.Skirting(trim).Where(t=>t.wall.id==side).ToList();
        Check(jambs.Count==2 && jambs[0].b==cut.left && jambs[1].a==cut.right,"trim stops at floor glazing");
        var wall=Block.Build(p).Where(b=>b.kind==Part.Wall && b.source==side).ToList();
        Check(wall.Count(b=>b.y0==0)==2 && wall.Count(b=>b.y0==2400)==1 && wall.All(b=>b.Shaped),"arc leaves an empty aperture");
        Reject(()=>p.PlaceFrame(door,side,middle,900,2100,0));
        Reject(()=>p.ResizePortal(f,-10,cut.right,0,2400));
        Reject(()=>p.DivideWall(side,middle,middle));
        var narrow=p.ResizePortal(f,cut.left+600,cut.right-600,300,2250);
        Check(narrow.Skirting(trim).Count(t=>t.wall.id==side)==1,"trim restored under raised window");
        var straight=narrow.Bend(side,0);
        var reset=straight.PortalAt(f.anchor);
        Check(!reset.path.free && reset.vertical && reset.line==1000 && (reset.left+reset.right)/2==5300,
            "moving from local curve to world units");
        Check(straight.fixtures.Last().roofScope==-1 && straight.fixtures.Last().x==1000,"return to rectangular roof");
        for(int bow=-1850;bow<=2700;bow+=50)
        {
            if(bow==0)continue;
            var q=straight.Bend(side,bow);var port=q.PortalAt(f.anchor);
            Check(port.path.bow==bow && port.right-port.left==5400 && port.bottom==300,"bend keeps window dimensions");
            Check(Math.Abs(port.path.Station(port.path.OnWall(port.left,50))-port.left)<.02,"wall station roundtrip");
            var roofFit=q.fixtures.Last();
            Check(q.UsesRoofContour(roofFit) && roofFit.roofScope==-1,"profile follows bend");
            var loop=q.RoofContours(roofFit,0).Single();
            double area=0;
            for(int i=0;i<loop.Length;i++)area+=loop[i].Cross(loop[(i+1)%loop.Length])*.5;
            Check(Math.Abs(area-q.rooms.Single().Area)<80000,"roof area tracks curve");
        }
        var batch=room.Bend(side,1250).PlaceFrame(glass,side,1300,1400,2400,0)
            .PlaceFrame(door,side,4500,1100,2130,0).SetFixture(trim);
        Check(batch.Skirting(trim).Count(t=>t.wall.id==side)==3,"arc has two separate gaps");
        var split=batch.DivideWall(side,2600,2600);
        Check(split.openings.Single().wall!=split.cuts.Single().host,"split between door and window");
        var join=split.JoinWall(side);
        Check(join.GetWall(join.openings.Single().wall).free && join.openings.Single().wall==join.cuts.Single().host,"joined arc owns both");
        var slant=room.DrawSegment(6500,2000,8500,8600);
        var shared=slant.walls.Single(w=>w.Shared);
        slant=slant.PlaceFrame(door,shared.id,1800,1000,2100,0)
            .PlaceFrame(glass,shared.id,4600,1800,1300,900).FitRoof(roof);
        var installed=slant.fixtures.Last();
        Check(slant.RoofContours(installed,0).Count==1,"no internal roof ridge from skew partition");
        foreach(var r in slant.rooms)
        {
            trim.anchor=r.id;
            var runs=slant.Skirting(trim).Where(t=>t.wall.id==shared.id).ToList();
            Check(runs.Count==2 && runs[0].b==1300 && runs[1].a==2300,"both sides clear the door");
            var scoped=slant.FitRoof(roof,r.id);
            var ring=scoped.RoofContours(scoped.fixtures.Last(),0).Single();
            Check(ring.Any(v=>v.X==6500) && ring.Any(v=>v.X==8500),"single bay respects slant");
        }
        var circle=new Layout().CircleRoom(0,0,3200);
        foreach(var c in circle.walls)
            circle=circle.PlaceFrame(glass,c.id,c.Length/2,4100,2400,0);
        var fitted=circle.FitRoof(roof);
        Check(fitted.RoofContours(fitted.fixtures.Last(),330).Single().All(v=>Math.Abs(v.Length-3530)<2),
            "circular eave independent of wall direction");
        var step=new Layout().Add(0,0,10500,7000).Add(2000,7000,6500,9400);
        step=step.Bend(step.walls.First(w=>w.vertical && w.line==0).id,1600).FitRoof(roof);
        var path=step.RoofContours(step.fixtures.Last(),330).Single();
        Check(path.Any(v=>v.X==6830 && v.Z==7330) && path.Any(v=>v.X==1670 && v.Z==7330),
            "fit both recessed corners alongside arc");
    }

    public static void Main()
    {
        CurvedPlan();
        CurvedArchitecture();
        DuplexRegression();
        WallSegments();
        var p=Layout.Sample();
        FurnitureRegression(); EditingRegression(); SelectionRegression(); FinishRegression(); StoreyRegression(); ProfileRegression();
        var q=new Layout().Add(8000,4000,0,0).Split(true,5000,4000,0);
        Check(Shape(p)==Shape(q) && q.walls.Count==7 && q.corners.Count==6,"T1");
        var w=p.walls.Single(s=>s.Shared);
        Check(w.Length==4000 && w.vertical,"Shared");
        var moved=p.Push(w.id,500);
        Check(moved.rooms[0].Area==22000000 && moved.rooms[1].Area==10000000,"T2");
        Check(moved.GetWall(w.id).line==5500 && moved.GetWall(w.id).start==w.start,"Stable ids");
        Check(p.GetWall(w.id).line==5000 && p.rooms[0].Area==20000000,"No source mutation");
        Check(moved.openings.Single().wall==w.id && moved.openings[0].offset==2000,"Opening follows wall");
        Check(Shape(moved.Push(w.id,-500))==Shape(p),"Round trip");
        var t=new Layout().Add(0,0,6000,4000).Add(0,4000,3000,7000);
        var tw=t.walls.Single(s=>s.Shared);
        Check(tw.Length==3000 && t.walls.Any(s=>!s.vertical && s.line==4000 && s.a==3000 && !s.Shared),"T3");
        Reject(()=>t.Push(tw.id,100));
        foreach(int dir in new[]{500,-500})
        {
            var adjust=t.Push(tw.id,dir);
            Check(adjust.rooms.Count==2 && adjust.rooms.Sum(r=>r.Area)==33000000,"Partial wall footprint");
            Check(adjust.walls.Any(s=>s.line==4000 && !s.vertical && s.a==3000 && s.b==6000),"Pinned outer edge");
            Check(Shape(adjust.Push(tw.id,-dir))==Shape(t),"Return partial wall");
            Solids(adjust);
        }
        Solids(t); Solids(moved);
        Reject(()=>moved.Split(false,2000,0,5500));
        Reject(()=>moved.Door(w.id,3900,1000,2100,p.openings[0].id));
        Reject(()=>moved.Door(w.id,2500,900));
        Reject(()=>moved.Push(w.id,2400));
        Reject(()=>moved.Add(0,0,1000,1000));
        Check(moved.openings.Count==1,"T4 retained");
        var split=moved.Split(false,1000,0,5500);
        var d=split.openings.Single();
        Check(split.GetWall(d.wall).a==1000 && d.offset==1000 && d.id==p.openings[0].id,"T4 rehost");
        var pushed=split.Push(d.wall,-500);
        var pinned=split.walls.Single(k=>k.Shared && k.vertical && k.a==0);
        Check(pushed.GetWall(d.wall).line==5000 && pushed.GetWall(pinned.id).line==5500,"Only the grabbed segment moves at a T");
        Check(pushed.GetWall(pinned.id).b==1000 && pushed.rooms.Count==3,"Pinned segment keeps its endpoints");
        Check(Shape(pushed.Push(d.wall,500))==Shape(split),"T returns to original shape");
        Check(split.CloseDoor(d.id).openings.Count==0,"Close door");
        Solids(pushed);
        var corner=new Layout().Add(-1000,-1000,0,0).Add(0,0,1000,1000);
        Check(!corner.walls.Any(s=>s.Shared),"Contact at corner");
        Solids(corner);
        var gap=new Layout().Add(0,0,3000,4000).Add(5000,0,8000,4000);
        int advancing=gap.walls.Single(s=>s.vertical && s.line==3000).id;
        int stationary=gap.walls.Single(s=>s.vertical && s.line==5000).id;
        var join=gap.Door(stationary,2000,1000).Push(advancing,2000);
        Check(Shape(join)==Shape(p) && join.corners.Count==6 && join.openings.Single().wall==join.walls.Single(s=>s.Shared).id,"Merged endpoints");
        Solids(join);
        Reject(()=>gap.Door(advancing,2000,1000).Door(stationary,2000,1000).Push(advancing,2000));
        var axis=new Layout().Add(0,0,4000,8000).Split(false,5000,0,4000);
        var across=axis.walls.Single(s=>s.Shared);
        var horizontal=axis.Door(across.id,1000,900).Door(across.id,3000,1000).Push(across.id,500);
        Check(horizontal.GetWall(across.id).line==5500,"Z push");
        Solids(horizontal);
        for(int i=600;i<7400;i+=100)
        {
            var test=p.Push(w.id,i-5000);
            Check(test.rooms.Sum(r=>r.Area)==32000000,"Area invariant");
            Solids(test);
        }
        var chain=new Layout().Split(false,0,0,5000).Split(true,5000,0,2000)
            .Split(false,2000,5000,3000).Split(true,3000,2000,4000).Split(false,4000,3000,0);
        Check(chain.rooms.Count==0 && chain.walls.Count==5,"Open L");
        var lShape=chain.Split(true,0,4000,0);
        Check(lShape.rooms.Single().Area==16000000 && lShape.Floors.Sum(r=>r.Area)==16000000,"L floor");
        Solids(lShape);
        var open=lShape.RemoveWall(lShape.walls[0].id);
        Check(open.rooms.Count==0 && open.Floors.Count==0,"Unseal");
        var spur=lShape.Split(true,1000,0,2000);
        Check(spur.rooms.Count==1 && spur.rooms[0].Area==16000000,"Half-height plan segment");
        var cross=spur.Split(true,1000,2000,4000);
        Check(cross.rooms.Count==2 && cross.rooms.Sum(r=>r.Area)==16000000,"Join to divide");
        Solids(cross);
        var duplicate=cross.Split(true,1000,4000,0);
        Check(Shape(duplicate)==Shape(cross),"Collinear replay");
        var free=new Layout().Split(true,0,0,3000);
        Check(free.Push(free.walls[0].id,500).walls.Single().line==500,"Independent wall");
        var inner=new Layout().Add(0,0,6000,6000).Split(true,2000,2000,4000)
            .Split(false,4000,2000,4000).Split(true,4000,4000,2000).Split(false,2000,4000,2000);
        Check(inner.rooms.Count==2 && inner.rooms.Sum(r=>r.Area)==36000000,"Nested walls");
        Solids(inner);
        var divided=new Layout().Add(0,0,8000,4000).Split(true,4000,0,4000).Split(false,2000,0,8000);
        var pick=divided.walls.Single(k=>k.vertical && k.Shared && k.a==2000);
        var fixedLower=divided.walls.Single(k=>k.vertical && k.Shared && k.a==0);
        int sideDoor=divided.walls.Single(k=>!k.vertical && k.a==4000 && k.line==4000).id;
        divided=divided.Door(sideDoor,5700,1000);
        foreach(int dist in new[]{-800,500})
        {
            var edited=divided.Push(pick.id,dist);
            var op=edited.openings.Single();
            Check(edited.GetWall(op.wall).a+op.offset==5700,"Adjacent door stays at world position");
            Check(edited.GetWall(fixedLower.id).line==4000 && edited.GetWall(fixedLower.id).b==2000,"Cross pinned");
            Check(edited.rooms.Count==4 && edited.rooms.Count(r=>r.Area==8000000)==2,"Two untouched rooms at cross");
            Check(Shape(edited.Push(pick.id,-dist))==Shape(divided),"Cross returns");
            Solids(edited);
        }
        Reject(()=>divided.Push(pick.id,1300));
        Reject(()=>gap.Push(advancing,2500));
        var lone=new Layout().Add(0,0,5000,4000);
        foreach(var edge in lone.walls)
        {
            var annex=lone.AttachRoom(edge.id);
            var link=annex.GetWall(annex.openings.Single().wall);
            Check(annex.rooms.Count==2 && link.id==edge.id && link.Shared &&
                annex.rooms.Sum(r=>r.Area)==20000000+3000*edge.Length,"Add room on any side");
            Check(annex.openings.Single().offset==edge.Length/2,"Centre door");
            Reject(()=>annex.AttachRoom(edge.id));
            Solids(annex);
        }
        var rightEdge=lone.walls.Single(k=>k.vertical && k.line==5000);
        var reuse=lone.Door(rightEdge.id,1200,800).AttachRoom(rightEdge.id);
        Check(reuse.openings.Single().offset==1200 && reuse.openings.Single().width==800,"Reuse existing door");
        Reject(()=>gap.AttachRoom(advancing));
        var thin=new Layout().Add(0,0,700,1500);
        Reject(()=>thin.AttachRoom(thin.walls.First(k=>!k.vertical).id));
        Check(gap.rooms.Count==2 && gap.openings.Count==0 && thin.openings.Count==0,"No partial annex");
        var boxes=new Layout().Box(0,0,2000,1000,1500);
        int boxId=boxes.solids.Single().source;
        var tall=boxes.Face(boxId,1,true,500,false);
        Check(tall.Solid(boxId).y1==2000 && boxes.Solid(boxId).y1==1500,"Height");
        var extended=tall.Face(boxId,0,false,-500,true);
        Check(extended.solids.Count==2 && extended.solids[1].x0==-500,"Extrude");
        Reject(()=>extended.Face(boxId,0,false,-500,false));
        Reject(()=>tall.Face(boxId,1,true,-2000,false));
        var hole=tall.Cut(boxId,2,500,1500,100,1800);
        bool Filled(Layout plan,int x,int y,int z) => Block.Build(plan).Any(s=>
            s.x0<=x && s.x1>x && s.y0<=y && s.y1>y && s.z0<=z && s.z1>z);
        Check(hole.solids.Count==1 && hole.cuts.Count==1 && Block.Build(hole).Count()==4 &&
              !Filled(hole,1000,500,450) && Filled(hole,1000,90,450),"Non-destructive window");
        var screen=new Layout().Box(900,4750,3600,5050,2260);
        int panel=screen.solids.Single().source;
        var win=screen.Cut(panel,2,1250,3250,760,1920);
        var cut=win.cuts.Single();
        foreach(int edge in new[]{1150,1350})
        {
            var resize=cut; resize.left=edge;
            var fit=win.SetCut(resize);
            Check(Filled(fit,edge-1,1200,4900) && !Filled(fit,edge,1200,4900),"resize jamb");
            Check(Filled(fit,1200,700,4900) && Filled(fit,1200,2100,4900),"no seams");
            Solids(fit);
        }
        var shifted=cut; shifted.Offset(100,200);
        var translated=win.SetCut(shifted);
        Check(translated.cuts.Single().id==cut.id && Filled(translated,1300,1000,4900) && !Filled(translated,3300,1800,4900),"move cut");
        var restored=translated.RemoveCut(cut.id);
        Check(restored.solids.Single().Equals(screen.Solid(panel)) && Block.Build(restored).Single().source==panel && Filled(restored,2200,1200,4900),"heal");
        var movedPanel=win.Slide(panel,250,200);
        Check(movedPanel.cuts[0].left==1500 && movedPanel.cuts[0].Plane(movedPanel.Solid(panel))==5250,"move host");
        Check(win.RemoveSolid(panel).cuts.Count==0,"remove host");
        var repeated=win.Cut(panel,2,1000,1600,300,600);
        Check(repeated.cuts.Count==2 && !Filled(repeated,1550,400,4900) && !Filled(repeated,1550,1100,4900),"second cut spans first cut's pieces");
        var overlap=win.Cut(panel,2,1000,1800,400,900).RemoveCut(cut.id);
        Check(!Filled(overlap,1500,850,4900) && Filled(overlap,2000,1500,4900),"overlap edits independent");
        var seam=new Layout().Box(0,0,1000,200,2000).Box(1000,0,2000,200,2000)
            .Box(2100,0,3000,200,2000).Box(0,500,2000,700,2000);
        var span=seam.Cut(seam.solids[0].source,2,600,2700,700,1600);
        Check(span.cuts[0].targets.Length==2 && span.cuts[0].right==2000 &&
              !Filled(span,1500,800,50) && Filled(span,2300,800,50) && Filled(span,1500,800,550),"coplanar only");
        Solids(span);
        foreach(bool side in new[]{true,false})
        for(int k=0;k<3;k++)
        {
            var cube=new Layout().Box(0,0,1000,1000,1000);
            var tool=new Cutout{host=cube.solids[0].source,axis=k,positive=side,left=100,right=800,bottom=200,top=900,depth=200};
            var recess=cube.SetCut(tool);
            var xyz=new[]{500,500,500}; xyz[k]=side?900:100;
            Check(!Filled(recess,xyz[0],xyz[1],xyz[2]) && Filled(recess,500,500,500),"recess from correct side");
            Solids(recess);
        }
        var exterior=lone.walls.Single(k=>!k.vertical && k.line==0);
        var glass=new Cutout{wall=true,host=exterior.id,axis=2,left=3000,right=4500,bottom=900,top=2100};
        var glazed=lone.SetCut(glass);
        Check(!Filled(glazed,3500,1300,0) && Filled(glazed,3500,890,0) && Filled(glazed,3500,2110,0),"wall opening");
        var movedGlass=glazed.Push(exterior.id,-400);
        Check(!Filled(movedGlass,3500,1300,-400) && Filled(movedGlass,3500,300,-400),"follows wall");
        var parted=glazed.Split(true,2000,0,4000);
        Check(parted.cuts.Single().host!=exterior.id && !Filled(parted,3500,1300,0),"wall split rehost");
        Reject(()=>glazed.Door(exterior.id,3600,1000));
        Conflict(glazed.cuts.Single().id,()=>glazed.Split(true,3500,0,4000));
        Check(glazed.RemoveWall(exterior.id).cuts.Count==0,"delete wall");
        Solids(parted);
        Solids(hole);
        Check(extended.RemoveSolid(boxId).solids.Count==1,"Remove solid");
        CourtyardJoins();
        ProfiledDuplex();
        Architecture();
        RoofAndBrush();
        Console.WriteLine($"PASS / {assertions} assertions. Rooms, walls, cuts, group editing, profiles, finishes, levels, brush, trim, roof fitting and fixtures.");
    }
}
