using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace NaRoom
{
    public static partial class SceneBuilder
    {
        public static NaRoomDocument Active()
        {
            var scene = SceneManager.GetActiveScene();
            if (!scene.isLoaded) return null;
            if(current && current.gameObject.scene==scene) return current;
            return scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<NaRoomDocument>(true)).FirstOrDefault(d=>d.level==0);
        }

        static void GuardScene()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || PrefabStageUtility.GetCurrentPrefabStage() != null)
                throw new LayoutError("请回到普通场景并退出播放，再编辑户型。");
        }

        public static NaRoomDocument New(Layout plan)
        {
            GuardScene();
            if (Active() != null) throw new LayoutError("当前场景已有图纸，请在新场景中创建另一套户型。");
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            try
            {
                var go = new GameObject("NaRoom · 户型图纸") { tag = "EditorOnly" };
                var doc = go.AddComponent<NaRoomDocument>();
                Undo.RegisterCreatedObjectUndo(go, "新建户型");
                Apply(doc,plan,"新建户型");
                Undo.CollapseUndoOperations(group);
                return doc;
            }
            catch
            {
                Undo.RevertAllDownToGroup(group);
                throw;
            }
        }

        static void GuardOwnership(NaRoomDocument doc)
        {
            if (!doc || doc.gameObject.scene!=SceneManager.GetActiveScene()) throw new LayoutError("请回到图纸所在的场景。");
            if (!doc.output)
            {
                if (doc.owned.Any(g => g)) throw new LayoutError("生成根节点缺失，请撤销上次层级修改。");
                return;
            }
            var root = doc.output.transform;
            if (root.parent || root.position != doc.Offset || root.rotation != doc.Turn ||
                root.localScale != Vector3.one || root.gameObject.scene != doc.gameObject.scene ||
                root.GetComponents<Component>().Length != 1)
                throw new LayoutError("生成根节点已改动，请还原位置、层级和组件后重试。");
            var owned = new HashSet<GameObject>(doc.owned);
            var modules = new HashSet<GameObject>(doc.architecture ?? new List<GameObject>());
            // Accept only tracked roof, station and opening child trees.
            var far=new HashSet<Transform>();
            var seats=FurnitureStations.Owned(doc);
            seats.UnionWith(OpeningBuilder.Owned(doc));
            if(doc.roofDistant!=null)
            for(int i=0;i<doc.roofDistant.Count;i++)
            {
                var renderer=doc.roofDistant[i];
                if(!renderer) continue;
                var group=doc.roofGroups!=null && i<doc.roofGroups.Count?doc.roofGroups[i]:null;
                if(!group || !owned.Contains(group.gameObject) || renderer.transform.parent!=group.transform ||
                    renderer.transform.childCount!=0 || renderer.GetComponents<Component>().Any(c=>
                        !(c is Transform || c is MeshFilter || c==renderer)))
                    throw new LayoutError("远景屋顶带有手动改动，请把自建物件移出生成层级后重试。");
                far.Add(renderer.transform);
            }
            foreach (Transform child in root)
            {
                var foreign=child.Cast<Transform>().FirstOrDefault(t=>!far.Contains(t) && !seats.Contains(t));
                int boxLimit=modules.Contains(child.gameObject) || child.GetComponent<MeshCollider>()?0:1;
                if (!owned.Contains(child.gameObject) || foreign || child.GetComponents<BoxCollider>().Length>boxLimit ||
                    child.GetComponents<Component>().Any(c => !(c is Transform || c is MeshRenderer || c is MeshFilter || c is BoxCollider ||
                        c is MeshCollider mc && doc.builtColliders!=null && doc.builtColliders.Contains(mc) ||
                        c is LODGroup lod && doc.roofGroups!=null && doc.roofGroups.Contains(lod))))
                {
                    var target = foreign ? foreign : child;
                    EditorGUIUtility.PingObject(target.gameObject);
                    throw new LayoutError("已保护手动物件「"+target.name+"」。请先把它移出生成层级。");
                }
            }
            if (doc.owned.Any(g => g && g.transform.parent != root))
                throw new LayoutError("部分生成物已被移到别处。请先还原层级，避免重复生成。");
        }

        internal static Material[] Palette(NaRoomDocument doc)
        {
            var path = AssetDatabase.GetAssetPath(MonoScript.FromMonoBehaviour(doc));
            string folder=Path.GetDirectoryName(path).Replace('\\','/');
            FixtureMesh.ModuleRoot=folder+"/Editor/Modules/";
            string dir = folder+"/Palette/";
            return new[]{"Stone","Sand","Mist","Chalk","Teal","Oak","Iron","Porcelain","Glass","Slate","Brass"}.Concat(FixtureMesh.CraftMaterials).Select(n =>
                AssetDatabase.LoadAssetAtPath<Material>(dir+n+".mat")).ToArray();
        }

        static GameObject Cube(Block b,GameObject root)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.transform.SetParent(root.transform,false);
            go.name = b.kind + " " + b.source;
            go.transform.localPosition = new Vector3(b.x0+b.x1,b.y0+b.y1,b.z0+b.z1)*0.0005f;
            go.transform.localScale = new Vector3(b.x1-b.x0,b.y1-b.y0,b.z1-b.z0)*0.001f;
            return go;
        }

        // Index only a complete, verifiable generation. Explicit rebuilds, old
        // scenes with missing pieces, structural and finish changes use the
        // normal full build. Never deduce ownership from a name alone.
        sealed class Reuse
        {
            // Generated slab contours are recomputed arrays. Compare their
            // coordinates, not the array instances, across plan snapshots.
            sealed class BlockKey:IEqualityComparer<Block>
            {
                public int GetHashCode(Block b)=>unchecked(b.source*397 ^ b.x0*31 ^ b.z0 ^ b.y0);
                public bool Equals(Block a,Block b)
                {
                    var left=a.path;var right=b.path;
                    a.path=b.path=null;
                    return a.Equals(b) && (ReferenceEquals(left,right) ||
                        left!=null && right!=null && left.SequenceEqual(right));
                }
            }
            readonly Dictionary<Block,GameObject> blocks=new Dictionary<Block,GameObject>(new BlockKey());
            readonly Dictionary<int,GameObject> parts=new Dictionary<int,GameObject>();
            readonly HashSet<GameObject> stale;
            public readonly HashSet<Mesh> retired;
            public readonly GameObject[] decor;

            internal static Reuse Match(NaRoomDocument doc,Layout next,bool boxEdit,bool refit)
            {
                var old=doc.plan;
                if(old.fixtures.Any(f=>f.Operable) || next.fixtures.Any(f=>f.Operable))return null;
                if(!doc.output || old==next && !refit || old.hasUpper!=next.hasUpper ||
                    !old.rooms.SequenceEqual(next.rooms) || !old.Floors.SequenceEqual(next.Floors) ||
                    !old.walls.SequenceEqual(next.walls) || !old.corners.SequenceEqual(next.corners) ||
                    !old.finishes.SequenceEqual(next.finishes) ||
                    !old.decor.SequenceEqual(next.decor) || old.fixtures.Count!=doc.architecture.Count ||
                    doc.owned.Any(g=>!g) || doc.builtMeshes.Any(m=>!m) || doc.builtColliders.Any(c=>!c) ||
                    doc.roofGroups.Count!=doc.roofDistant.Count || doc.roofGroups.Any(g=>!g) ||
                    doc.roofDistant.Any(r=>!r))return null;
                bool solids=!old.solids.SequenceEqual(next.solids);
                if(solids && !boxEdit)return null;
                bool ports=!old.openings.SequenceEqual(next.openings) || !old.cuts.SequenceEqual(next.cuts);
                if(!refit && !solids && !ports && old.fixtures.SequenceEqual(next.fixtures) &&
                    old.floorGaps.SequenceEqual(next.floorGaps) && old.voids.SequenceEqual(next.voids))return null;
                var prior=Block.Build(old).ToArray();
                int offset=prior.Length+doc.architecture.Count(g=>g);
                if(offset+old.decor.Count!=doc.owned.Count ||
                    !doc.owned.Skip(prior.Length).Take(offset-prior.Length).SequenceEqual(doc.architecture.Where(g=>g)))return null;
                if(doc.owned.Take(offset).Any(g=>!g.GetComponent<MeshFilter>() ||
                    !g.GetComponent<MeshFilter>().sharedMesh || !g.GetComponent<MeshRenderer>()))return null;
                var reuse=new Reuse(doc,offset);
                for(int i=0;i<prior.Length;i++)
                {
                    var b=prior[i];var go=doc.owned[i];
                    if(go.name!=b.kind+" "+b.source || reuse.blocks.ContainsKey(b) ||
                       go.transform.localPosition!=new Vector3(b.x0+b.x1,b.y0+b.y1,b.z0+b.z1)*.0005f ||
                       go.transform.localScale!=new Vector3(b.x1-b.x0,b.y1-b.y0,b.z1-b.z0)*.001f)return null;
                    if(!ports || b.kind!=Part.Infill)reuse.blocks.Add(b,go);
                }

                bool Changed(FixtureKind kind)=>!old.fixtures.Where(f=>f.kind==kind)
                    .SequenceEqual(next.fixtures.Where(f=>f.kind==kind));
                bool covers=Changed(FixtureKind.Roof);
                bool columns=Changed(FixtureKind.Column);
                bool surrounds=Changed(FixtureKind.Door) || Changed(FixtureKind.Window);
                bool porch=(solids || columns || Changed(FixtureKind.Beam)) &&
                    !old.Porches().SequenceEqual(next.Porches());
                var byId=next.fixtures.ToDictionary(f=>f.id);
                for(int i=0;i<old.fixtures.Count;i++)
                {
                    var f=old.fixtures[i];
                    if(!doc.architecture[i] || !byId.TryGetValue(f.id,out var n) || !n.Equals(f))continue;
                    // A beam can carry brackets at columns. Fitted eaves depend
                    // on porch supports. Frames and trims depend on apertures.
                    // Re-cut the adjoining slopes even if only the other room changed.
                    if(f.kind==FixtureKind.Roof && (refit && f.roofScope!=0 || covers && f.roofScope>0))continue;
                    if(surrounds && f.kind==FixtureKind.Skirt || columns && f.kind==FixtureKind.Beam || porch && f.kind==FixtureKind.Roof && f.roofScope<0 ||
                       (ports || solids) && (f.kind==FixtureKind.Skirt || f.Frame && !old.PortalAt(f.anchor).Equals(next.PortalAt(f.anchor))))continue;
                    reuse.parts.Add(f.id,doc.architecture[i]);
                }
                return reuse;
            }

            Reuse(NaRoomDocument doc,int offset)
            {
                stale=new HashSet<GameObject>(doc.owned.Take(offset));
                retired=new HashSet<Mesh>(doc.builtMeshes);
                decor=doc.owned.Skip(offset).ToArray();
            }
            public bool BlockObject(Block b,out GameObject go)=>blocks.TryGetValue(b,out go) && stale.Remove(go);
            public bool FixtureObject(Fixture f,out GameObject go)=>parts.TryGetValue(f.id,out go) && stale.Remove(go);

            // Assemble new pieces off-scene first. Retain authored furniture,
            // station components, both roof LODs and separate ramp colliders.
            public void Publish(NaRoomDocument doc,GameObject staging,string label,List<Mesh> built,
                List<MeshCollider> colliders,List<LODGroup> groups,List<MeshRenderer> distant)
            {
                foreach(var go in doc.owned.Take(doc.owned.Count-decor.Length))
                    if(!stale.Contains(go))retired.Remove(go.GetComponent<MeshFilter>().sharedMesh);
                foreach(var c in doc.builtColliders)
                    if(!stale.Contains(c.gameObject)){colliders.Add(c);retired.Remove(c.sharedMesh);}
                for(int i=0;i<doc.roofGroups.Count;i++)
                {
                    var group=doc.roofGroups[i];
                    if(stale.Contains(group.gameObject))continue;
                    var far=doc.roofDistant[i];
                    groups.Add(group);distant.Add(far);
                    retired.Remove(far.GetComponent<MeshFilter>().sharedMesh);
                }
                foreach(var mesh in doc.builtMeshes)if(!retired.Contains(mesh))built.Add(mesh);
                foreach(var child in staging.transform.Cast<Transform>().ToArray())
                {
                    child.SetParent(doc.output.transform,false);
                    Undo.RegisterCreatedObjectUndo(child.gameObject,label);
                }
                Object.DestroyImmediate(staging);
                Undo.RegisterCompleteObjectUndo(doc,label);
                foreach(var go in stale)Undo.DestroyObjectImmediate(go);
            }
        }

        static void BuildLevel(NaRoomDocument doc, Layout next, string label,bool boxEdit=false,bool refit=false)
        {
            GuardScene();
            GuardOwnership(doc);
            var blocks = Block.Build(next).ToArray();
            var reuse=Reuse.Match(doc,next,boxEdit,refit);
            var above=doc.above && next.fixtures.Any(t=>t.kind==FixtureKind.Roof && t.roofScope!=0)
                ? FixtureMesh.Clearance(doc) : null;
            Material[] colors = Palette(doc);
            var pieces = new List<GameObject>();
            var ceilings = new List<GameObject>();
            var architecture = new List<GameObject>();
            var actions=new List<Component>();
            var built = new List<Mesh>();
            var colliders = new List<MeshCollider>();
            var groups = new List<LODGroup>();
            var distant = new List<MeshRenderer>();
            var root = new GameObject("NaRoom · 白盒");
            bool registered = false;
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            try
            {
                root.SetActive(false);
                root.transform.SetPositionAndRotation(doc.Offset,doc.Turn);
                if(doc.level>0) root.name+=" · "+(doc.level+1)+"F";
                foreach (var b in blocks)
                {
                    if(reuse!=null && reuse.BlockObject(b,out var kept))
                    {
                        pieces.Add(kept);
                        if(b.kind==Part.Ceiling)ceilings.Add(kept);
                        continue;
                    }
                    var go = Cube(b,root);
                    int material = b.kind == Part.Floor ? 1 + (next.rooms.FindIndex(r => r.id == b.source) % 2)
                        : b.kind == Part.Ceiling ? 3 : b.kind==Part.Solid ? 4 : 0;
                    var finish=colors[material];
                    if(doc.plaster && (material==0 || b.kind==Part.Lintel || b.kind==Part.Ceiling)) finish=doc.plaster;
                    if(doc.plinth && b.kind==Part.Solid) finish=doc.plinth;
                    if(finish) go.GetComponent<MeshRenderer>().sharedMaterial=finish;
                    if(b.Shaped || b.kind==Part.Infill)
                    {
                        var cut=b.kind==Part.Infill?next.cuts.Find(c=>c.id==b.source):default;
                        var profile=ProfileMesh.Build(b,cut);
                        built.Add(profile);
                        if(cut.wall) FinishMesh.CoatPatch(go,profile,cut,next,finish,colors);
                        else if(b.kind==Part.Wall)
                        {
                            var w=next.GetWall(b.source);
                            FinishMesh.CoatProfile(go,profile,w.vertical?0:2,next.FinishAt(Part.Wall,w.id,-1),
                                next.FinishAt(Part.Wall,w.id,1),finish,colors,w);
                        }
                        else if(b.kind==Part.Floor || b.kind==Part.Ceiling)
                        {
                            var coat=next.FinishAt(b.kind,b.source);
                            FinishMesh.CoatProfile(go,profile,1,b.kind==Part.Ceiling?coat:default,
                                b.kind==Part.Floor?coat:default,finish,colors);
                        }
                        go.transform.localRotation=Quaternion.Euler(0,b.yaw,0);
                        go.GetComponent<MeshFilter>().sharedMesh=profile;
                        Object.DestroyImmediate(go.GetComponent<BoxCollider>());
                        var body=go.AddComponent<MeshCollider>();
                        body.sharedMesh=profile;colliders.Add(body);
                        if(b.kind==Part.Infill && !cut.wall)
                            go.GetComponent<MeshRenderer>().sharedMaterial=doc.plinth?doc.plinth:colors[4];
                    }
                    else
                    {
                        var surf=FinishMesh.Apply(go,next,b,finish,colors);
                        if(surf) built.Add(surf);
                    }
                    if (b.kind == Part.Ceiling) ceilings.Add(go);
                    pieces.Add(go);
                }
                if(next.fixtures!=null)
                foreach(var f in next.fixtures)
                {
                    if(reuse!=null && reuse.FixtureObject(f,out var kept))
                    {pieces.Add(kept);architecture.Add(kept);continue;}
                    var shape=f.Operable?FixtureMesh.OperableFrame(next,f,false):FixtureMesh.Build(next,f,above:above);
                    if(shape.Empty) { architecture.Add(null); continue; }
                    var go=new GameObject("NaRoom "+f.kind+" "+f.id);
                    go.transform.SetParent(root.transform,false);
                    var mesh=shape.Bake(go.name);
                    built.Add(mesh);
                    go.AddComponent<MeshFilter>().sharedMesh=mesh;
                    var near=go.AddComponent<MeshRenderer>();
                    near.sharedMaterials=shape.Slots.Select(slot=>colors[slot]??colors[0]).ToArray();
                    if(f.AutoRoofDetail)
                    {
                        var simple=f;simple.plain=true;
                        var lite=FixtureMesh.Build(next,simple,above:above);
                        var low=new GameObject("远景 · "+f.id);
                        low.transform.SetParent(go.transform,false);
                        var reduced=lite.Bake(go.name+" Far");built.Add(reduced);
                        low.AddComponent<MeshFilter>().sharedMesh=reduced;
                        var far=low.AddComponent<MeshRenderer>();
                        far.sharedMaterials=lite.Slots.Select(slot=>colors[slot]??colors[0]).ToArray();
                        var lod=go.AddComponent<LODGroup>();
                        lod.SetLODs(new[]{new LOD(.23f,new Renderer[]{near}),new LOD(0,new Renderer[]{far})});
                        lod.RecalculateBounds();
                        groups.Add(lod);distant.Add(far);
                    }
                    if(shape.Solid)
                    {
                        Mesh collision=mesh;
                        if(f.Operable)
                        {
                            collision=FixtureMesh.OperableFrame(next,f,true).Bake(go.name+" Body");
                            built.Add(collision);
                        }
                        else if(shape.ramp!=null)
                        {
                            collision=shape.ramp.Bake(go.name+" Walk");
                            built.Add(collision);
                        }
                        else if(f.Dressed)
                        {
                            collision=FixtureMesh.Physical(next,f,above).Bake(go.name+" Body");
                            built.Add(collision);
                        }
                        else if(!f.plain)
                        {
                            // Keep decorative hardware and seams out of physics.
                            var basic=f;basic.plain=true;
                            collision=FixtureMesh.Build(next,basic,above:above).Bake(go.name+" Body");
                            built.Add(collision);
                        }
                        var collider=go.AddComponent<MeshCollider>();
                        collider.sharedMesh=collision;
                        colliders.Add(collider);
                    }
                    if(f.Operable)OpeningBuilder.Attach(go,next.PortalAt(f.anchor),f,colors,built,actions);
                    pieces.Add(go);
                    architecture.Add(go);
                }
                if(reuse!=null)pieces.AddRange(reuse.decor);
                else foreach(var item in next.decor) pieces.Add(SpawnDecor(root,item));
                foreach(var mesh in built) Undo.RegisterCreatedObjectUndo(mesh,label);
                if(reuse!=null)
                {
                    reuse.Publish(doc,root,label,built,colliders,groups,distant);
                    root=doc.output;registered=true;
                }
                else
                {
                    root.SetActive(true);
                    Undo.RegisterCreatedObjectUndo(root,label);registered=true;
                    Undo.RegisterCompleteObjectUndo(doc,label);
                    if(doc.output)Undo.DestroyObjectImmediate(doc.output);
                }
                if(doc.builtMeshes!=null)
                    foreach(var old in doc.builtMeshes)
                        if(old && (reuse==null || reuse.retired.Contains(old)) && !AssetDatabase.Contains(old))
                            Undo.DestroyObjectImmediate(old);
                doc.builtMeshes=built;
                doc.builtColliders=colliders;
                doc.roofGroups=groups;
                doc.roofDistant=distant;
                doc.architecture=architecture;
                doc.openingParts=actions;
                doc.plan = next;
                doc.output = root;
                doc.owned = pieces;
                if(reuse==null)doc.stationParts=FurnitureStations.Inventory(pieces,next.decor.Count);
                doc.ceilings = ceilings;
                EditorUtility.SetDirty(doc);
                EditorSceneManager.MarkSceneDirty(doc.gameObject.scene);
                Undo.SetCurrentGroupName(label);
                Undo.CollapseUndoOperations(group);
                Undo.IncrementCurrentGroup();
            }
            catch
            {
                Undo.RevertAllDownToGroup(group);
                if(!registered)
                {
                    if(root)Object.DestroyImmediate(root);
                    foreach(var mesh in built)
                        if(mesh && !doc.builtMeshes.Contains(mesh) && !AssetDatabase.Contains(mesh))
                            Object.DestroyImmediate(mesh);
                }
                throw;
            }
        }
    }
}
