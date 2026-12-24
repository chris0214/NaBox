using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object=UnityEngine.Object;

namespace NaRoom
{
    public static class RoofCheck
    {
        static void Require(bool value,string msg)
        {
            if(!value)throw new InvalidOperationException("NaRoom QA ROOF "+msg);
        }
        static int checks,probes;
        static void Topology(RoofNet net,string name)
        {
            double area=0;
            foreach(var p in net.panels)
            {
                var origin=p.v[0];
                for(int i=1;i<p.v.Count-1;i++)
                {
                    var a=p.v[i]-origin;var b=p.v[i+1]-origin;
                    area+=.5*((double)a.x*b.y-(double)a.y*b.x);
                }
            }
            var expected=net.floor.Sum(r=>(double)r.width*r.height);
            Require(Math.Abs(area-expected)<.0001*expected+.00002,name+" area "+area+" vs "+expected);
            Require(net.breaks==0,name+" unmatched interior segments "+net.breaks);
            Require(net.uncovered==0,name+" unsealed height jumps "+net.uncovered);
            Require(net.seams.Any(s=>s.valley),name+" missing valley");
            checks++;
        }

        // Rasterise just the actual tiled submesh, without plates, floor,
        // overlapping decoration or colliders masking a hole in the skin.
        static void Coverage(Mesh mesh,int slot,RoofNet net,string name)
        {
            const int nx=77,nz=69;
            var hits=new int[nx,nz];
            var tris=mesh.GetTriangles(slot);var v=mesh.vertices;
            Vector2 Scale(Vector3 p)=>new Vector2(
                (p.x-net.origin.x)*net.scale.x*nx/net.lengthX-.37513f,
                (p.z-net.origin.y)*net.scale.y*nz/net.lengthZ-.61293f);
            float Cross(Vector2 a,Vector2 b)=>a.x*b.y-a.y*b.x;
            for(int i=0;i<tris.Length;i+=3)
            {
                var a=Scale(v[tris[i]]);var b=Scale(v[tris[i+1]]);var c=Scale(v[tris[i+2]]);
                var min=Vector2.Max(Vector2.zero,Vector2.Min(a,Vector2.Min(b,c)));
                var max=Vector2.Min(new Vector2(nx-1,nz-1),Vector2.Max(a,Vector2.Max(b,c)));
                for(int x=Mathf.CeilToInt(min.x);x<=max.x;x++)
                for(int z=Mathf.CeilToInt(min.y);z<=max.y;z++)
                {
                    var p=new Vector2(x,z);
                    if(Cross(b-a,p-a)<=0 && Cross(c-b,p-b)<=0 && Cross(a-c,p-c)<=0)hits[x,z]++;
                }
            }
            for(int i=0;i<nx;i++)
            for(int j=0;j<nz;j++)
            {
                var p=new Vector2(net.lengthX*(i+.37513f)/nx,net.lengthZ*(j+.61293f)/nz);
                int expected=net.floor.Any(r=>r.Contains(p))?1:0;
                Require(hits[i,j]==expected,name+" roof skin at "+p+" hits "+hits[i,j]+" expected "+expected);
                probes++;
            }
        }
        static void Meshes()
        {
            var types=new[]{Craft.Original,Craft.Jiangnan,Craft.Kyoto,Craft.Classical,Craft.Gothic,Craft.Deco};
            int count=0;
            foreach(string key in new[]{"L","T","U","Step","Yard"})
            foreach(var family in types)
            for(int style=0;style<5;style++)
            foreach(bool reverse in new[]{false,true})
            foreach(bool lite in new[]{false,true})
            {
                var p=RoofReview.Wing(key,family,style);
                var f=p.fixtures.Last();
                f.plain=lite;f.reverse=reverse;
                var label=key+" "+family+" "+style+" reverse "+reverse+" lite "+lite;
                var group=RoofNet.Islands(p.RoofBays(f),FixtureMesh.Eaves(f)).Single();
                var net=new RoofNet(group,f,!lite);
                if(style>=2) Topology(net,label);
                var shape=FixtureMesh.Build(p,f);
                var m=shape.Bake("Joined");
                try
                {
                    Require(m.bounds.size.magnitude<30 && m.uv.Length==m.vertexCount && m.triangles.Length>0,label+" bounds");
                    Require(m.normals.All(n=>n.sqrMagnitude>.7f && n.sqrMagnitude<1.1f),label+" normals");
                    if(family==Craft.Kyoto || family==Craft.Jiangnan)
                    {
                        Require(m.subMeshCount<=2 && m.tangents.Length==m.vertexCount &&
                            m.tangents.All(t=>t.sqrMagnitude>0 && t.sqrMagnitude<3),label+" slots or tangents");
                        if(style>=2)
                        {
                            int i=Array.FindIndex(shape.Slots.ToArray(),id=>id==38 || id==39);
                            Require(i>=0,label+" missing tiled surface");
                            Coverage(m,i,net,label);
                        }
                    }
                    count++;
                }
                finally {Object.DestroyImmediate(m);}
            }
            Debug.Log("NaRoom QA ROOF meshes="+count+" skin samples="+probes);
        }
        static void Irregular()
        {
            var rng=new System.Random(5191);
            for(int n=0;n<60;n++)
            {
                var p=new Layout().Add(0,0,9800,rng.Next(2760,4580));
                var z=p.rooms[0].z1;
                p=p.Add(0,z,rng.Next(1700,4320),z+rng.Next(1000,6820))
                   .Add(rng.Next(5540,7910),z,9800,z+rng.Next(1300,5630));
                var roof=Fixture.Make(FixtureKind.Roof,2+n%3);
                roof.craft=n%2==0?Craft.Kyoto:Craft.Jiangnan;
                roof.overhang=rng.Next(0,2030);roof.reverse=n%7<3;
                var f=p.FitRoof(roof).fixtures.Single();
                var group=RoofNet.Islands(p.RoofBays(f),FixtureMesh.Eaves(f)).Single();
                Topology(new RoofNet(group,f,true),"offset wings "+n);
            }
        }
        // A curved eave on a hipped roof still has two sharp hips at each
        // end. A circular roof instead closes smoothly at an integral U repeat.
        static void Profiled(Layout plan,Craft craft,int style,bool circle)
        {
            var cap=Fixture.Make(FixtureKind.Roof,style);
            cap.craft=craft;cap.height=1900;cap.overhang=450;
            plan=plan.FitRoof(cap);
            var shape=FixtureMesh.Build(plan,plan.fixtures.Single());
            var mesh=shape.Bake("Profiled roof");
            try
            {
                int slot=Array.IndexOf(shape.Slots.ToArray(),craft==Craft.Jiangnan?38:35);
                Require(slot>=0,"missing profiled tile material");
                var t=mesh.GetTriangles(slot);
                var v=mesh.vertices;var n=mesh.normals;var uv=mesh.uv;
                var seen=new Dictionary<(Vector3Int,Vector3Int),(int a,int b)>();
                var corners=new bool[4];
                int wraps=0;
                for(int j=0;j<t.Length;j+=3)
                {
                    var normal=Vector3.Cross(v[t[j+1]]-v[t[j]],v[t[j+2]]-v[t[j]]);
                    if(normal.y<=1e-10f)continue;
                    for(int k=0;k<3;k++)
                    {
                        int a=t[j+k],b=t[j+(k+1)%3];
                        Require(Vector3.Dot(normal,n[a])>0,"inverted tile");
                        var p=Vector3Int.RoundToInt(v[a]*10000);var q=Vector3Int.RoundToInt(v[b]*10000);
                        if(!seen.TryGetValue((q,p),out var other)){seen[(p,q)]=(a,b);continue;}
                        var d=v[a]-v[b];
                        float angle=Mathf.Max(Vector3.Angle(n[a],n[other.b]),Vector3.Angle(n[b],n[other.a]));
                        if(circle)
                        {
                            var x=uv[a]-uv[other.b];var y=uv[b]-uv[other.a];
                            if(x.sqrMagnitude+y.sqrMagnitude<4e-7f)continue;
                            Require(Mathf.Abs(x.x-Mathf.Round(x.x))<.0001f && Mathf.Abs(x.y)<.0001f &&
                                (x-y).sqrMagnitude<1e-7f && angle<.2f,"round roof seam");
                            wraps++;
                        }
                        else if(angle>10 && Mathf.Abs(d.x)>.0001f && Mathf.Abs(d.z)>.0001f && Mathf.Abs(d.y)>.0001f)
                        {
                            var mid=(v[a]+v[b])*.5f-mesh.bounds.center;
                            corners[(mid.x>0?1:0)+(mid.z>0?2:0)]=true;
                        }
                    }
                }
                Require(circle?wraps>0:corners.All(c=>c),"missing circular wrap or hard hip");
            }
            finally{Object.DestroyImmediate(mesh);}
        }

        static void ProfiledRoofs()
        {
            var p=new Layout().Add(1000,2000,11000,8600);
            p=p.Bend(p.walls.Single(w=>w.vertical && w.line==1000).id,1800);
            p=p.RoundCorner(p.walls.Single(w=>w.vertical && w.line==11000).end,1200);
            Profiled(p,Craft.Gothic,3,false);
            var round=new Layout().CircleRoom(0,0,3900);
            foreach(var family in new[]{Craft.Gothic,Craft.Jiangnan})
            foreach(int style in new[]{3,4})Profiled(round,family,style,true);
        }

        // Compare both rendered skins along the shared cuts. Identical
        // footprints alone miss a step between differently subdivided slopes.
        static void WingJunctions()
        {
            var plan=new Layout().Add(0,12000,20000,18000).Add(0,4000,5000,12000)
                .Add(15000,4000,20000,12000).Add(0,0,7600,4000).Add(12400,0,20000,4000);
            var arc=plan.walls.Single(w=>w.vertical && w.line==0 && w.a==4000);
            var corner=plan.walls.Single(w=>w.vertical && w.line==20000 && w.a==0);
            plan=plan.Bend(arc.id,1500).MoveCorner(corner.start,18800,0);
            foreach(var room in plan.rooms.ToArray())
            {
                var cap=Fixture.Make(FixtureKind.Roof,room.z0==4000?2:3);
                cap.craft=Craft.Jiangnan;cap.overhang=660;cap.height=1900;
                plan=plan.FitRoof(cap,room.id);
            }
            var samples=new Dictionary<(int,int),double>();
            int matched=0;
            foreach(var f in plan.fixtures)
            {
                var ring=plan.RoofContours(f,FixtureMesh.Eaves(f),plan.RoofGroup(f),out var shared).Single();
                var shape=FixtureMesh.Build(plan,f);
                var mesh=shape.Bake("Junction");
                try
                {
                    var v=mesh.vertices;
                    var t=mesh.GetTriangles(Array.IndexOf(shape.Slots.ToArray(),38));
                    double Height(PlanPoint point)
                    {
                        double top=double.NegativeInfinity;
                        for(int j=0;j<t.Length;j+=3)
                        {
                            var a=v[t[j]];var b=v[t[j+1]];var c=v[t[j+2]];
                            var ab=new PlanPoint(b.x-a.x,b.z-a.z);var ac=new PlanPoint(c.x-a.x,c.z-a.z);
                            var d=ab.Cross(ac);
                            if(d>=-1e-10)continue;
                            var delta=point*.001-new PlanPoint(a.x,a.z);
                            double u=delta.Cross(ac)/d,w=ab.Cross(delta)/d;
                            // Compare perpendicular distances in metres, even on skinny triangles.
                            if(u*d>2e-6*ac.Length || w*d>2e-6*ab.Length || (1-u-w)*d>2e-6*(ac-ab).Length)continue;
                            top=Math.Max(top,a.y+(b.y-a.y)*u+(c.y-a.y)*w);
                        }
                        return top;
                    }
                    Require(double.IsNegativeInfinity(Height(new PlanPoint(10000,8000))),"courtyard covered");
                    for(int i=0;i<ring.Length;i++)
                    {
                        if(!shared[0][i])continue;
                        for(int j=0;j<51;j++)
                        {
                            var p=ring[i]+(ring[(i+1)%ring.Length]-ring[i])*((j+.5)/51);
                            var h=Height(p);
                            Require(h>0,"missing tile along junction");
                            var key=(p.X,p.Z);
                            if(!samples.TryGetValue(key,out var other)){samples.Add(key,h);continue;}
                            Require(Math.Abs(h-other)<.0005,"height jump between tiled wings");
                            samples.Remove(key);matched++;
                        }
                    }
                }
                finally{Object.DestroyImmediate(mesh);}
            }
            Require(matched==4*51 && samples.Count==0,"unpaired roof junction");
            Debug.Log("NaRoom QA ROOF PASS mixed wing samples="+matched+" and profiled roofs");
        }

        // Cover the surrounding strip, never the occupied upper floor or
        // the well in it. Check the actual rendered and collision triangles.
        static void Setbacks()
        {
            var p=new Layout().Add(0,0,12000,9000).Stack(out _);
            var roof=Fixture.Make(FixtureKind.Roof,3);
            roof.craft=Craft.Kyoto;roof.height=1550;roof.overhang=600;
            p=p.FitRoof(roof);
            var f=p.fixtures.Single();
            var room=new Layout().Add(2900,2000,8800,7200);
            var east=room.walls.Single(w=>w.vertical && w.line==8800);
            var window=Fixture.Make(FixtureKind.Window,2);
            var glazed=room.PlaceFrame(window,east.id,4500,1650,1250,900);
            var profiles=new[]{room,glazed,room.Bend(east.id,1050),room.MoveCorner(east.start,7400,2000),
                new Layout().Add(2900,2000,8800,4000).Add(2900,4000,5400,7200)};
            int count=0;
            foreach(var upper in profiles)
            {
                upper.floorGaps.Add(new Room{x0=3600,x1=4600,z0=2400,z1=3600});
                var cut=new FixtureMesh.Setback(upper);
                for(int mode=0;mode<3;mode++)
                {
                    var part=f;
                    if(mode==1)part.plain=true;
                    var shape=mode==2?FixtureMesh.Physical(p,part,cut):FixtureMesh.Build(p,part,above:cut);
                    var mesh=shape.Bake("Setback");
                    try
                    {
                        var v=mesh.vertices;var tris=mesh.triangles;
                        float Height(int x,int z)
                        {
                            var q=new Vector2(x*.001f,z*.001f);
                            float height=-1;
                            Vector2 At(int j)=>new Vector2(v[tris[j]].x,v[tris[j]].z);
                            float Cross(Vector2 a,Vector2 b)=>a.x*b.y-a.y*b.x;
                            for(int i=0;i<tris.Length;i+=3)
                            {
                                var a=At(i);var b=At(i+1)-a;var c=At(i+2)-a;
                                float d=Cross(b,c);
                                if(d>=-1e-9f)continue;
                                float u=Cross(q-a,c)/d,w=Cross(b,q-a)/d;
                                if(u>=-1e-6f && w>=-1e-6f && u+w<=1.000001f)
                                    height=Math.Max(height,(1-u-w)*v[tris[i]].y+u*v[tris[i+1]].y+w*v[tris[i+2]].y);
                            }
                            return height;
                        }
                        Require(Height(3880,2770)<0,"roof blocks upper stair");
                        Require(Height(1880,3190)>3,"uncovered setback");
                        foreach(var pt in new[]{(6750,5250),(9150,4520),(8120,2960)})
                        {
                            bool occupied=upper.Floors.Any(r=>r.ContainsPoint(pt.Item1,pt.Item2));
                            Require((Height(pt.Item1,pt.Item2)<0)==occupied,"upper footprint mismatch");
                        }
                        if(upper==glazed)Require(Height(8900,4500)>3 && Height(8900,4500)<3.9f,"sill obstructed "+mode+" "+Height(8900,4500));
                        count++;
                    }
                    finally{Object.DestroyImmediate(mesh);}
                }
            }
            Debug.Log("NaRoom QA ROOF PASS setback meshes="+count);
        }

        public static void Run()
        {
            CraftMaterials.RequireLab();
            EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects,NewSceneMode.Single);
            var doc=SceneBuilder.New(new Layout());
            var colors=SceneBuilder.Palette(doc);
            for(int i=38;i<=40;i++)Require(colors[i] && colors[i].mainTexture &&
                colors[i].GetTexture("_BumpMap") && colors[i].IsKeywordEnabled("_NORMALMAP"),"missing relief");
            checks=probes=0;
            Meshes();Irregular();ProfiledRoofs();WingJunctions();Setbacks();
            var p=RoofReview.Wing("Pair",Craft.Kyoto);
            var f=p.fixtures.Single();
            var groups=RoofNet.Islands(p.RoofBays(f),FixtureMesh.Eaves(f));
            Require(groups.Count==2 && groups.Sum(v=>v.eave)<630,"alley blocked");
            foreach(string key in new[]{"L","T","U","Yard","Step","Pair"})
            {
                var input=RoofReview.Wing(key,Craft.Kyoto);
                SceneBuilder.Apply(doc,input,"贴合异形屋顶");
                Physics.SyncTransforms();
                bool HasRoof(float x,float z)=>Physics.Raycast(new Vector3(x,8,z),Vector3.down,5.081f);
                foreach(var bay in input.RoofBays(input.fixtures.Last()))
                    Require(HasRoof((bay.x0+bay.x1)*.0005f,(bay.z0+bay.z1)*.0005f),key+" missing body");
                if(key=="Yard" || key=="U")Require(!HasRoof(4,5.5f),key+" court blocked");
                if(key=="Pair")Require(!HasRoof(8.215f,2),"alley collision");
                if(key=="L")Require(!HasRoof(6.5f,6.5f),"L corner collision");
                if(key=="T")Require(!HasRoof(1,6.5f),"T corner collision");
            }
            Debug.Log("NaRoom QA ROOF PASS topology="+checks+" collision and courtyards");
        }
    }
}
