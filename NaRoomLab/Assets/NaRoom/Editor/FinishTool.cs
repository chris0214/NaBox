using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace NaRoom
{
    internal static class FinishMesh
    {
        static Material Resolve(Finish f,Material fallback,Material[] palette)
        {
            Material mat=fallback;
            if(f.repeat>0)
            {
                mat=palette.FirstOrDefault(m=>m && m.name==f.material);
                if(!mat && (f.material=="Plaster" || f.material=="Paving"))
                    mat=AssetDatabase.LoadAssetAtPath<Material>(System.IO.Path.GetDirectoryName(AssetDatabase.GetAssetPath(palette[0])).Replace('\\','/')+"/"+f.material+".mat");
                if(!mat) mat=AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(f.material));
                if(!mat) throw new LayoutError("找不到装修材质，请恢复材质资源或清除对应饰面。");
            }
            return mat;
        }

        // A shaped opening fills the corners of the rectangular cut with a
        // profile. Continue the host wall's two independent finishes across it.
        internal static void CoatPatch(GameObject go,Mesh mesh,Cutout cut,Layout plan,Material fallback,Material[] palette)
        {
            var minus=plan.FinishAt(Part.Wall,cut.host,-1);
            var plus=plan.FinishAt(Part.Wall,cut.host,1);
            CoatProfile(go,mesh,cut.axis,minus,plus,fallback,palette);
        }

        internal static void CoatProfile(GameObject go,Mesh mesh,int axis,Finish minus,Finish plus,
            Material fallback,Material[] palette,Wall wall=default)
        {
            if(minus.repeat==0 && plus.repeat==0 && !wall.free) return;
            var materials=new List<Material>();
            var groups=new List<List<int>>();
            var vertices=mesh.vertices;var normals=mesh.normals;var uv=mesh.uv;
            var tris=mesh.triangles;
            var face=new[]{minus,default,plus};
            var slots=new int[3];
            for(int i=0;i<3;i++)
            {
                var mat=Resolve(face[i],fallback,palette);
                slots[i]=materials.IndexOf(mat);
                if(slots[i]<0) {slots[i]=materials.Count;materials.Add(mat);groups.Add(new List<int>());}
            }
            // ProfileMesh gives every triangle its own vertices. Interpolate the
            // curved faces analytically, leaving caps, seams and reveals hard.
            var size=go.transform.localScale;
            var inverse=new Vector3(1/size.x,1/size.y,1/size.z);
            foreach(int index in tris)
            {
                int side=1+Mathf.RoundToInt(normals[index][axis]);
                var pt=go.transform.localPosition+Vector3.Scale(vertices[index],size);
                float along=pt[axis==0?2:0];
                if(wall.free)
                {
                    var q=new PlanPoint(pt.x*1000,pt.z*1000);
                    double t=wall.Project(q);
                    var n=wall.Direction(t).Left;
                    var normal=new Vector3((float)n.x,0,(float)n.z);
                    float dot=Vector3.Dot(Vector3.Scale(normals[index],inverse).normalized,normal);
                    side=Mathf.Abs(dot)>.90f?(dot>0?2:0):1;
                    if(side!=1)
                    {
                        normals[index]=Vector3.Scale(normal*(side-1),size).normalized;
                        along=(float)(t*wall.Length+(q-wall.At(t)).Dot(wall.Direction(t)))*.001f;
                    }
                }
                groups[slots[side]].Add(index);
                if(face[side].repeat==0)continue;
                uv[index]=new Vector2(along,pt[axis==1?2:1])*(1000f/face[side].repeat);
            }
            if(wall.free)mesh.normals=normals;
            mesh.uv=uv;mesh.subMeshCount=groups.Count;
            for(int i=0;i<groups.Count;i++) mesh.SetTriangles(groups[i],i);
            mesh.RecalculateTangents();
            go.GetComponent<MeshRenderer>().sharedMaterials=materials.ToArray();
        }

        // Unwrap in metres before applying the cube's non-uniform transform.
        // Adjacent fragments sample the same coordinates across an opening.
        internal static Mesh Apply(GameObject go,Layout plan,Block b,Material fallback,Material[] palette)
        {
            if(plan.finishes==null || plan.finishes.Count==0 || b.kind==Part.Solid) return null;
            var faces=new Finish[6];
            if(b.kind==Part.Floor || b.kind==Part.Ceiling)
                faces[b.kind==Part.Floor?3:2]=plan.FinishAt(b.kind,b.source);
            else if(b.kind==Part.Joint)
            {
                foreach(var w in plan.walls.Where(v=>v.start==b.source || v.end==b.source))
                for(int sign=-1;sign<=1;sign+=2)
                {
                    var f=plan.FinishAt(Part.Wall,w.id,sign);
                    if(f.repeat>0) faces[(w.vertical?0:4)+(sign>0?1:0)]=f;
                }
            }
            else
            {
                var wall=plan.GetWall(b.source);
                int start=wall.vertical?0:4;
                faces[start]=plan.FinishAt(Part.Wall,b.source,-1);
                faces[start+1]=plan.FinishAt(Part.Wall,b.source,1);
            }
            if(!faces.Any(f=>f.repeat>0)) return null;
            var points=new List<Vector3>();var uv=new List<Vector2>();
            var materials=new List<Material>(); var groups=new List<List<int>>();
            for(int face=0;face<6;face++)
            {
                int axis=face/2;
                var f=faces[face];
                var mat=Resolve(f,fallback,palette);
                int slot=materials.IndexOf(mat);
                if(slot<0) {slot=materials.Count;materials.Add(mat);groups.Add(new List<int>());}
                Vector3 n=Vector3.zero;n[axis]=(face%2==0?-1:1);
                var u=axis==0?Vector3.forward:Vector3.right;
                var v=Vector3.Cross(n,u);
                int i=points.Count;
                foreach(var pt in new[]{n-u-v,n+u-v,n+u+v,n-u+v})
                {
                    points.Add(pt*.5f);
                    var p=go.transform.localPosition+Vector3.Scale(pt*.5f,go.transform.localScale);
                    uv.Add(f.repeat>0?new Vector2(p[axis==0?2:0],p[axis==1?2:1])*(1000f/f.repeat):
                        new Vector2(Vector3.Dot(pt,u)+1,Vector3.Dot(pt,v)+1)*.5f);
                }
                groups[slot].AddRange(new[]{i,i+1,i+2,i,i+2,i+3});
            }
            var mesh=new Mesh{name="NaRoom Finish "+b.source};
            mesh.SetVertices(points);mesh.SetUVs(0,uv);mesh.subMeshCount=groups.Count;
            for(int i=0;i<groups.Count;i++) mesh.SetTriangles(groups[i],i);
            mesh.RecalculateNormals();mesh.RecalculateTangents();
            go.GetComponent<MeshFilter>().sharedMesh=mesh;
            go.GetComponent<MeshRenderer>().sharedMaterials=materials.ToArray();
            return mesh;
        }
    }

    public sealed partial class NaRoomWindow
    {
        static readonly string[] Coats={"地板","整间墙面","单面墙","吊顶"};
        static readonly string[] CoatingKeys={"Oak","Walnut","Cypress","Plaster","Porcelain","Paving","Sage","Jade","Slate"};
        static readonly string[] CoatingLabels={"浅橡木","胡桃木","桧木","灰泥","瓷白","石砖","鼠尾草","青玉","石板"};
        int finishPart,finishChoice,repeatMM=1000,dropMM=120;
        bool eraseCoat;
        Material customCoat;
        void FinishPanel()
        {
            finishPart=GUILayout.SelectionGrid(finishPart,Coats,2,GUILayout.Height(54));
            GUILayout.Space(6);
            EditorGUI.BeginChangeCheck();
            finishChoice=GUILayout.SelectionGrid(finishChoice,CoatingLabels,3,GUILayout.Height(72));
            if(EditorGUI.EndChangeCheck()) {customCoat=null;eraseCoat=false;}
            customCoat=(Material)EditorGUILayout.ObjectField("自选材质",customCoat,typeof(Material),false);
            repeatMM=EditorGUILayout.IntSlider("每次重复 (mm)",repeatMM,50,5000);
            if(finishPart==3) dropMM=EditorGUILayout.IntSlider("吊顶下降 (mm)",dropMM,0,1000);
            eraseCoat=EditorGUILayout.ToggleLeft("恢复默认表面",eraseCoat);
            GUILayout.Label("单面设置优先。清除单面设置后，恢复整间墙面的材质。",EditorStyles.wordWrappedLabel);
            if(GUILayout.Button("回到编辑    Esc")) ChangeMode(Mode.Smart);
        }
        bool CoatingInput(SceneView view,Event e,int id)
        {
            if(mode!=Mode.Finish) return false;
            if(e.type==EventType.Layout) HandleUtility.AddDefaultControl(id);
            if(e.type==EventType.KeyDown && !EditorGUIUtility.editingTextField)
            {
                if(e.keyCode==KeyCode.Escape) ChangeMode(Mode.Smart);
                else return true;
                e.Use();return true;
            }
            if(e.alt || e.button!=0 || e.type!=EventType.MouseDown || HandleUtility.nearestControl!=id || GUIUtility.hotControl!=0) return true;
            var ray=SheetRay(e.mousePosition);
            var p=target.plan;
            SafeEdit(()=>
            {
                var f=new Finish{part=finishPart==3?Part.Ceiling:finishPart==0?Part.Floor:Part.Wall,
                    repeat=repeatMM,drop=finishPart==3?dropMM:0,material=CoatingKeys[finishChoice]};
                if(customCoat && !eraseCoat)
                {
                    string path=AssetDatabase.GetAssetPath(customCoat);
                    if(!path.EndsWith(".mat",StringComparison.OrdinalIgnoreCase))
                        throw new LayoutError("请拖入项目中的独立 .mat 材质。");
                    f.material=AssetDatabase.AssetPathToGUID(path);
                }
                if(finishPart==2)
                {
                    var hit=Surface(ray,false);
                    if(Top(view) || !hit.Valid || hit.block.kind!=Part.Wall && hit.block.kind!=Part.Lintel ||
                        hit.axis!=(p.GetWall(hit.block.source).vertical?0:2))
                        throw new LayoutError("请在三维中点击墙的正面或背面。");
                    f.wall=hit.block.source;f.side=hit.positive?1:-1;
                }
                else
                {
                    if(!new Plane(Vector3.up,0).Raycast(ray,out float t)) throw new LayoutError("请点击地面。");
                    var point=ray.GetPoint(t)*1000;
                    f.room=p.Floors.Find(r=>r.Profiled?r.ContainsPoint(Mathf.RoundToInt(point.x),Mathf.RoundToInt(point.z)):r.x0<=point.x && point.x<r.x1 && r.z0<=point.z && point.z<r.z1).id;
                }
                return p.Decorate(f,eraseCoat);
            },"铺设"+Coats[finishPart]);
            e.Use();Repaint();view.Repaint();return true;
        }
    }
}
