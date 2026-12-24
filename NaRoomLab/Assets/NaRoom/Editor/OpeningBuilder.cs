using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
#if UDONSHARP
using UdonSharp;
using UdonSharpEditor;
#endif

namespace NaRoom
{
    internal sealed partial class FixtureMesh
    {
        bool openingFrame;
        internal static FixtureMesh OperableFrame(Layout plan,Fixture f,bool physical)
        {
            var port=plan.PortalAt(f.anchor);
            if(port.path.bow!=0)throw new LayoutError("弧墙只能装固定门窗，请先关闭交互。");
            if(physical)f.plain=true;
            var m=new FixtureMesh(f){openingFrame=true};
            m.joinery=m.Rich;
            if(f.Dressed)m.StyledPortal(port,physical);
            else m.Frame(port,plan);
            m.FollowOpening(port);
            return m;
        }

        internal static FixtureMesh MovingLeaf(Fixture f,float span,float h,int sign,int columns)
        {
            f.count=columns;
            var m=new FixtureMesh(f);
            m.joinery=m.Rich;
            float w=span-.008f;
            var p=new Panel(m,new Vector3(sign*span*.5f,.009f,0),Vector3.right*sign,Vector3.forward);
            h-=.018f;
            if(f.kind==FixtureKind.Door)
            {
                if(!m.Rich || w<.26f || h<.52f)p.Block(0,h*.5f,w,h,.044f,f.Dressed?m.Timber:Wood);
                else if(f.Dressed)m.DoorLeaf(p,w,h);
                else m.OakLeaf(p,w,h);
            }
            else if(f.Dressed && m.Rich && w>.28f && h>.36f)m.WindowLights(p,w,h,0,true);
            else
            {
                float b=Mathf.Min(.033f,w*.14f,h*.14f);
                p.Rim(0,h*.5f,w,h,b,.058f,Dark);
                Grid(p,w-2*b,h-2*b,b,b*.72f,Dark,columns,f.rows);
                if(f.detail)p.Block(0,h*.5f,w-2*b,h-2*b,.014f,Glass);
            }
            return m;
        }
    }

    internal static class OpeningBuilder
    {
        internal static HashSet<Transform> Owned(NaRoomDocument doc)
        {
            var roots=new HashSet<Transform>();
            if(doc.openingParts==null || doc.openingParts.Count==0)return roots;
            var known=new HashSet<Component>(doc.openingParts);
            if(known.Any(c=>!c))throw new LayoutError("交互门窗的组件丢失，请先还原。");
            int count=0;
            foreach(var t in known.OfType<Transform>())
            {
                if(!t.parent || !doc.architecture.Contains(t.parent.gameObject))continue;
                var parts=t.GetComponentsInChildren<Component>(true);
                if(parts.Any(c=>!c || !known.Contains(c)))throw new LayoutError("交互门窗下有手动物件，请先移出。");
                count+=parts.Length;
                roots.Add(t);
            }
            if(count!=known.Count)throw new LayoutError("交互门窗层级已更改，请先还原。");
            return roots;
        }
#if UDONSHARP
        static void Prepare()
        {
            var type=typeof(NaBoxOpening);
            if(UdonSharpEditorUtility.GetUdonSharpProgramAsset(type))return;
            var script=AssetDatabase.LoadAssetAtPath<MonoScript>("Assets/NaRoom/NaBoxOpening.cs");
            if(!script)throw new LayoutError("请将 NaBoxOpening.cs 放回 Assets/NaRoom 文件夹。");
            var program=ScriptableObject.CreateInstance<UdonSharpProgramAsset>();
            program.sourceCsScript=script;
            program.ScriptVersion=UdonSharpProgramVersion.CurrentVersion;
            AssetDatabase.CreateAsset(program,AssetDatabase.GenerateUniqueAssetPath("Assets/NaBoxOpening.asset"));
            AssetDatabase.SaveAssetIfDirty(program);
            UdonSharp.Compiler.UdonSharpCompilerV1.CompileSync();
        }
#endif
        internal static void Attach(GameObject frame,Portal a,Fixture f,Material[] colors,
            List<Mesh> meshes,List<Component> parts)
        {
            bool door=f.kind==FixtureKind.Door;
            float mid=(a.left+a.right)*.5f;
            float w=(a.right-a.left)*.001f,h=(a.top-a.bottom)*.001f;
            float b=door?0:Mathf.Min(f.width*.001f,Mathf.Min(w,h)*.18f);
            Vector3 across=a.vertical?Vector3.forward:Vector3.right;
            Vector3 pos=across*(mid*.001f)+(a.vertical?Vector3.right:Vector3.forward)*(a.line*.001f);
            if(a.path.free)
            {
                var q=a.path.OnWall(mid);var d=a.path.Direction(.5);
                pos=new Vector3((float)q.x,0,(float)q.z)*.001f;
                across=new Vector3((float)d.x,0,(float)d.z).normalized;
            }
            w-=2*b;h-=2*b;
            var pivot=new GameObject(door?"开关门":"开关窗");
            pivot.transform.SetParent(frame.transform,false);
            pivot.transform.localPosition=pos+Vector3.up*(a.bottom*.001f+b);
            pivot.transform.localRotation=Quaternion.LookRotation(Vector3.Cross(across,Vector3.up));
            float side=(a.vertical?-1:1)*(f.reverse?-1:1);
            float track=f.sliding?side*(a.thickness*.0005f+.094f):0;
            int n=door?f.style:Mathf.Min(2,f.count);
            float span=w/n;
            var area=pivot.AddComponent<BoxCollider>();
            area.center=new Vector3(0,h*.5f,0);
            area.size=new Vector3(w,h,Mathf.Max(.34f,Mathf.Abs(track)*2+.13f));
            area.isTrigger=true;
#if UDONSHARP
            Prepare();
            var action=pivot.AddUdonSharpComponent<NaBoxOpening>();
#else
            var action=pivot.AddComponent<NaBoxOpening>();
#endif
            action.shared=!f.localOnly;
            action.duration=f.DurationMs*.001f;
            action.angle=f.sliding?0:-side*f.Swing;
            action.travel=f.sliding?span:0;
            for(int i=0;i<n;i++)
            {
                int sign=i==0?1:-1;
                var leaf=new GameObject(i==0?"左扇":"右扇");
                leaf.transform.SetParent(pivot.transform,false);
                leaf.transform.localPosition=new Vector3(-sign*w*.5f,0,track);
                var model=FixtureMesh.MovingLeaf(f,span,h,sign,Mathf.Max(1,(f.count+n-1-i)/n));
                var mesh=model.Bake(leaf.name);meshes.Add(mesh);
                leaf.AddComponent<MeshFilter>().sharedMesh=mesh;
                leaf.AddComponent<MeshRenderer>().sharedMaterials=model.Slots.Select(s=>colors[s]??colors[0]).ToArray();
                var box=leaf.AddComponent<BoxCollider>();
                box.center=new Vector3(sign*span*.5f,h*.5f,0);
                box.size=new Vector3(span-.008f,h-.018f,.045f);
                if(i==0){action.first=leaf.transform;action.restA=leaf.transform.localPosition;}
                else {action.second=leaf.transform;action.restB=leaf.transform.localPosition;}
            }
#if UDONSHARP
            UdonSharpEditorUtility.CopyProxyToUdon(action);
            var backing=UdonSharpEditorUtility.GetBackingUdonBehaviour(action);
            backing.InteractionText=door?"开关门":"开关窗";
            backing.proximity=2.5f;
#endif
            parts.AddRange(pivot.GetComponentsInChildren<Component>(true));
        }
    }
}
