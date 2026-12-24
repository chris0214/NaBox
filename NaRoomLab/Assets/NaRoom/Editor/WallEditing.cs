using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace NaRoom
{
    public sealed partial class NaRoomWindow
    {
        int splitFrom,splitTo;
        Plane splitPlane;
        bool keepPartition;
        int partitionWall;
        Quaternion lastTilt=Quaternion.Euler(44,-28,0);
        bool tiltedOrtho=true;

        bool EditKeys(SceneView v,Event e)
        {
            if(e.type!=EventType.KeyDown || EditorGUIUtility.editingTextField || e.alt || e.control || e.command)return false;
            if(e.keyCode==KeyCode.Tab)
            {
                if(!dragging && !lifting)
                {
                    if(studio)EditingView(v,!Top(v));
                    else Frame(!Top(v));
                }
                e.Use();return true;
            }
            if(studio && e.keyCode==KeyCode.K && !dragging && !lifting && !stagingPart && !swapCard)
            {
                StudioMode(mode==Mode.Divide?Mode.Smart:Mode.Divide);
                e.Use();return true;
            }
            return false;
        }

        // A change of view must not release the selection, rebuild the plan or
        // reframe the whole building. Only the explicit overview button frames.
        internal void TurnView(SceneView v,bool overhead,bool instant=false)
        {
            if(!v || dragging || lifting || overhead==Top(v))return;
            UnlockPlan();
            if(overhead && PaintingCeiling && (v.rotation*Vector3.forward).y>0)
            {
                ceilingVisible=false;
                Frame(true);
                return;
            }
            if(overhead && (v.rotation*Vector3.forward).y>-.997f)
            {
                lastTilt=Quaternion.Inverse(target.Turn)*v.rotation;
                tiltedOrtho=v.orthographic;
            }
            hover=default;cutHover=wall=0;alignX=alignZ=null;
            if(!stagingPart && partID==0){ghost=null;partEdit=null;}
            if(brush && !swapCard)cursor=null;
            v.in2DMode=false;
            v.LookAt(v.pivot,target.Turn*(overhead?Quaternion.Euler(90,0,0):lastTilt),v.size,overhead || tiltedOrtho,instant);
            v.Repaint();Repaint();
        }

        // Only the current Scene camera gets the temporary geometry. Renderers
        // are restored by FinishPreviewCamera after that camera finishes.
        readonly Dictionary<Block,Mesh> curvePreviews=new Dictionary<Block,Mesh>();
        readonly Dictionary<(int level,int id),(Mesh mesh,Material[] materials)> bentModules=
            new Dictionary<(int,int),(Mesh,Material[])>();
        Material[] bentPalette;
        Layout curveSnapshot;
        Block[] curveBlocks;
        void ClearCurvePreview()
        {
            foreach(var mesh in curvePreviews.Values)if(mesh)DestroyImmediate(mesh);
            foreach(var pair in bentModules.Values)if(pair.mesh)DestroyImmediate(pair.mesh);
            bentModules.Clear();bentPalette=null;
            curvePreviews.Clear();curveSnapshot=null;curveBlocks=null;
        }
        Mesh PreviewProfile(Block b)
        {
            if(curvePreviews.TryGetValue(b,out var item))return item;
            var mesh=ProfileMesh.Build(b,default);
            mesh.hideFlags=HideFlags.HideAndDontSave;
            curvePreviews.Add(b,mesh);
            return mesh;
        }
        void PreviewArchitecture(SceneView v)
        {
            bool top=Top(v);
            if(top)return;
            bool pushing=dragging && (gesture==Mode.Push && !pressed.Solid && delta!=0 ||
                curveGrip.tool!=CurveTool.None) &&
                origin==target.plan && preview!=null && preview!=origin;
            if(sectionView)PreviewSection(v);
            bool aperture=dragging && gesture==Mode.Parts && pulled.kind!=GripKind.None &&
                draft.Frame && origin==target.plan && partEdit!=null && partEdit.HasShapes;
            bool fitting=(dragging || stagingPart) && mode==Mode.Parts && partID!=0 && partEdit!=null &&
                         draft.kind==FixtureKind.Roof && draft.roofScope!=0 && !hideRoof && !SectionFixture(draft);
            if(!pushing && !aperture && !fitting)return;
            var proposed=pushing?preview:partEdit;
            if(curveSnapshot!=proposed)
            {
                ClearCurvePreview();
                curveSnapshot=proposed;
                curveBlocks=fitting?null:Block.Build(proposed).ToArray();
            }
            void Hide(Renderer r)
            {
                if(!r || r.forceRenderingOff)return;
                previewCamera=v.camera;r.forceRenderingOff=true;movingProps.Add(r);
            }
            void Draw(GameObject go,Matrix4x4 m)
            {
                if(!go)return;
                var filter=go.GetComponent<MeshFilter>();var renderer=go.GetComponent<MeshRenderer>();
                if(!filter || !filter.sharedMesh || !renderer)return;
                var mats=renderer.sharedMaterials;
                for(int j=0;j<Math.Min(filter.sharedMesh.subMeshCount,mats.Length);j++)
                    if(mats[j])Graphics.DrawMesh(filter.sharedMesh,m,mats[j],0,v.camera,j);
            }
            void Module(NaRoomDocument doc,Layout plan,Fixture pending,GameObject go,FixtureMesh.Setback above)
            {
                var key=(doc.level,pending.id);
                if(!bentModules.TryGetValue(key,out var item))
                {
                    if(bentPalette==null)bentPalette=SceneBuilder.Palette(doc);
                    var model=FixtureMesh.Build(plan,pending,above:above);
                    item=(model.Empty?null:model.Bake("NaRoom wall preview"),
                        model.Slots.Select(slot=>bentPalette[slot]??bentPalette[0]).ToArray());
                    if(item.mesh)item.mesh.hideFlags=HideFlags.HideAndDontSave;
                    bentModules.Add(key,item);
                }
                if(go)foreach(var renderer in go.GetComponentsInChildren<Renderer>())Hide(renderer);
                if(item.mesh)for(int j=0;j<item.materials.Length;j++)
                    Graphics.DrawMesh(item.mesh,doc.Pose,item.materials[j],0,v.camera,j);
            }
            // Keep neighbouring slopes in the preview, including the strip of
            // roof newly exposed by dragging an upper wall in exterior view.
            if(pushing && !isolate && !hideRoof && !sectionActive && target.below)
            {
                var lower=target.below;
                FixtureMesh.Setback clearance=null;
                for(int i=0;i<lower.plan.fixtures.Count && i<lower.architecture.Count;i++)
                {
                    var f=lower.plan.fixtures[i];
                    if(f.kind!=FixtureKind.Roof || f.roofScope==0)continue;
                    if(clearance==null)clearance=new FixtureMesh.Setback(proposed);
                    Module(lower,lower.plan,f,lower.architecture[i],clearance);
                }
            }
            FixtureMesh.Setback setback=null;
            for(int i=0;i<target.plan.fixtures.Count && i<target.architecture.Count;i++)
            {
                var f=target.plan.fixtures[i];var go=target.architecture[i];
                if(!go && f.kind!=FixtureKind.Roof)continue;
                if(fitting && (f.kind!=FixtureKind.Roof || f.roofScope==0))continue;
                if(SectionFixture(f))continue;
                if(f.Frame)
                {
                    var port=origin.PortalAt(f.anchor);
                    var next=proposed.PortalAt(f.anchor);
                    if(port.Equals(next))continue;
                    if(!port.path.free && !next.path.free && !aperture && port.vertical==next.vertical &&
                       port.left==next.left && port.right==next.right)
                    {
                        var dir=port.vertical?Vector3.right:Vector3.forward;
                        Hide(go.GetComponent<Renderer>());
                        Draw(go,Matrix4x4.Translate(SiteDir(dir)*((next.line-port.line)*.001f))*go.transform.localToWorldMatrix);
                        continue;
                    }
                }
                else if(f.kind!=FixtureKind.Skirt &&
                        (f.kind!=FixtureKind.Roof || f.roofScope==0 || hideRoof || aperture))continue;
                var pending=proposed.fixtures.Find(k=>k.id==f.id);
                if(pending.id==0)continue;
                if(f.kind==FixtureKind.Roof && setback==null)setback=FixtureMesh.Clearance(target);
                Module(target,proposed,pending,go,setback);
            }
            if(fitting)return;
            if(blocks.Length>target.owned.Count)return;
            var nextBlocks=curveBlocks;
            var before=new HashSet<Block>(blocks);
            var after=new HashSet<Block>(nextBlocks);
            var sources=new Dictionary<(Part,int),GameObject>();
            GameObject wallTemplate=null,jointTemplate=null;
            for(int i=0;i<blocks.Length;i++)
            {
                var b=blocks[i];var go=target.owned[i];
                if(!go || b.kind==Part.Ceiling || b.kind==Part.Solid)continue;
                if(b.kind==Part.Wall && b.source==wall)wallTemplate=go;
                if(b.kind==Part.Joint)jointTemplate=go;
                sources[(b.kind,b.source)]=go;
                if(!after.Contains(b))Hide(go.GetComponent<Renderer>());
            }
            foreach(var b in nextBlocks)
            {
                if(b.kind==Part.Ceiling || b.kind==Part.Solid || before.Contains(b) || SectionBlock(b))continue;
                if(!sources.TryGetValue((b.kind,b.source),out var go))
                {
                    if(b.kind==Part.Floor)go=sources.Where(pair=>pair.Key.Item1==Part.Floor).Select(pair=>pair.Value).FirstOrDefault();
                    else go=b.kind==Part.Joint?jointTemplate:wallTemplate;
                }
                var bounds=BoundsOf(b);
                var matrix=SheetMatrix*Matrix4x4.TRS(bounds.center,Quaternion.Euler(0,b.yaw,0),bounds.size);
                if(go && (b.Shaped || origin.HasShapes) && (b.kind==Part.Wall || b.kind==Part.Floor))
                {
                    var material=go.GetComponent<MeshRenderer>().sharedMaterial;
                    if(material)Graphics.DrawMesh(PreviewProfile(b),matrix,material,0,v.camera);
                }
                else Draw(go,matrix);
            }
        }

        int Station(Wall w,Vector3 point)
        {
            int raw=w.free?Snap(w.Along(Mathf.RoundToInt(point.x*1000),Mathf.RoundToInt(point.z*1000))*.001f):w.vertical?Snap(point.z):Snap(point.x);
            if(raw<w.a+Layout.Thickness)return w.a;
            if(raw>w.b-Layout.Thickness)return w.b;
            return raw;
        }

        void DivideInput(SceneView view,Event e,int id)
        {
            if(dragging && (e.type==EventType.Ignore || origin!=target.plan || GUIUtility.hotControl!=id))
            {Release();view.Repaint();return;}
            if((e.type==EventType.KeyDown && e.keyCode==KeyCode.Escape) ||
                (e.type==EventType.MouseDown && e.button==1 && !e.alt))
            {StudioMode(Mode.Smart);e.Use();return;}
            if(e.type==EventType.Layout){if(!e.alt)HandleUtility.AddDefaultControl(id);return;}
            if(e.alt && !dragging || e.type!=EventType.MouseMove && e.type!=EventType.MouseDown &&
                e.type!=EventType.MouseDrag && e.type!=EventType.MouseUp)return;
            if(e.button!=0)return;
            if(!dragging)
            {
                if(e.type!=EventType.MouseMove && e.type!=EventType.MouseDown)return;
                bool found=Locate(view,e,out var w) && w.id!=0 && !hover.Solid;
                wall=found?w.id:0;
                if(found)splitFrom=splitTo=Station(w,pointer);
                view.Repaint();
                if(e.type!=EventType.MouseDown || GUIUtility.hotControl!=0 || HandleUtility.nearestControl!=id || Tools.viewToolActive)return;
                e.Use();
                if(!found){error="请点在墙面上，避开门窗。";Repaint();return;}
                var ray=SheetRay(e.mousePosition);
                Vector3 normal=WallAxis(w);
                if(Top(view) || Mathf.Abs(Vector3.Dot(ray.direction,normal))<.15f)normal=Vector3.up;
                splitPlane=new Plane(normal,pointer);
                hot=GUIUtility.hotControl=id;dragging=true;gesture=Mode.Divide;
                origin=target.plan;down=e.mousePosition;error=hint=null;Repaint();return;
            }
            if(e.type!=EventType.MouseDrag && e.type!=EventType.MouseUp)return;
            Wall host=origin.GetWall(wall);
            var cast=SheetRay(e.mousePosition);
            if(splitPlane.Raycast(cast,out float distance))
                splitTo=(e.mousePosition-down).sqrMagnitude<16?splitFrom:Station(host,cast.GetPoint(distance));
            if(e.type==EventType.MouseUp)
            {
                int a=Math.Min(splitFrom,splitTo),b=Math.Max(splitFrom,splitTo);
                var plan=origin;
                Release();
                if(SafeEdit(()=>plan.DivideWall(host.id,a,b),"分墙"))
                {
                    StudioMode(Mode.Smart);
                    var test=host.At(((a==b?Math.Min(a+80,host.b):(a+b)*.5)-host.a)/host.Length);
                    selected=host.free?target.plan.walls.OrderBy(s=>s.Distance(test)).First().id:
                        target.plan.walls.Find(s=>s.vertical==host.vertical && s.line==host.line &&
                        s.a==a && (a==b || s.b==b)).id;
                    hint=null;
                }
            }
            e.Use();view.Repaint();Repaint();
        }

        void DrawBreaks(Layout plan,bool top)
        {
            var up=top?Vector3.zero:Vector3.up*(Layout.Height*.001f);
            var before=Handles.zTest;var color=Handles.color;
            // In 3D a passive wall marker belongs behind a covering roof.
            Handles.zTest=top || mode==Mode.Divide?CompareFunction.Always:CompareFunction.LessEqual;
            void Mark(Wall w,int u,bool hot)
            {
                var foot=At(w,u);var pt=foot+up;
                Handles.color=hot?Warm:Active;
                if(!top)Handles.DrawAAPolyLine(hot?4:2,foot,pt);
                float radius=HandleUtility.GetHandleSize(pt)*(hot?.085f:.057f);
                Vector3 normal=SheetDir(SceneView.currentDrawingSceneView.camera.transform.forward);
                Handles.DrawSolidDisc(pt,normal,radius);Handles.color=Color.white;
                Handles.DrawSolidDisc(pt,normal,radius*.52f);
            }
            try
            {
                foreach(var w in plan.walls)
                {
                    if(!top && openSides.Contains(w.id))continue;
                    if(w.breakStart)Mark(w,w.a,false);
                    if(w.breakEnd && !plan.walls.Any(s=>s.start==w.end && s.breakStart && s.vertical==w.vertical))
                        Mark(w,w.b,false);
                    if(mode!=Mode.Divide || w.id!=wall)continue;
                    var a=At(w,splitFrom)+up;var b=At(w,splitTo)+up;
                    if(splitFrom!=splitTo)
                    {
                        Handles.color=Accent;
                    Handles.DrawAAPolyLine(8,Enumerable.Range(0,w.Steps+1).Select(i=>
                        At(w,splitFrom+(splitTo-splitFrom)*i/w.Steps)+up).ToArray());
                    Mark(w,splitFrom,true);
                    }
                    Mark(w,splitTo,true);
                    string message=splitFrom!=splitTo?$"选段 {Math.Abs(splitTo-splitFrom)*.001f:0.##} m":
                        $"两边 {(splitTo-w.a)*.001f:0.##} / {(w.b-splitTo)*.001f:0.##} m";
                    var point=(a+b)*.5f;
                    var camera=SceneView.currentDrawingSceneView.camera;
                    Vector3 direction=top && w.vertical?camera.transform.right:camera.transform.up;
                    Badge(point+direction*HandleUtility.GetHandleSize(point)*(top && w.vertical?.92f:.43f),message,Ink);
                }
            }
            finally{Handles.color=color;Handles.zTest=before;}
        }
    }
}
