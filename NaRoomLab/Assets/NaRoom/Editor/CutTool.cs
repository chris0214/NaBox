using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace NaRoom
{
    public sealed partial class NaRoomWindow
    {
        enum CutDrag { Draw, Move, Left, Right, Bottom, Top, Depth }
        int cutSelection,cutHover;
        CutDrag cutDrag,cutHandle;
        Cutout initialCut;
        bool cutSide,depthSliding;
        Rect depthTrack;

        static Vector3 FacePoint(Cutout c,Block host,bool positive,float u,float v)
        {
            var p=Vector3.zero;
            p[c.axis]=(positive?host.Max(c.axis):host.Min(c.axis))*.001f;
            p[c.U]=u*.001f; p[c.V]=v*.001f;
            return p;
        }

        static Vector3 CutGrip(Cutout c,Block host,bool side,CutDrag grip)
        {
            float u=grip==CutDrag.Left?c.left:grip==CutDrag.Right?c.right:(c.left+c.right)*.5f;
            float v=grip==CutDrag.Bottom?c.bottom:grip==CutDrag.Top?c.top:(c.bottom+c.top)*.5f;
            return FacePoint(c,host,side,u,v);
        }

        // A hole has no collider to pick. Intersect the face that owned it before
        // subtraction, but don't select through other geometry in front of it.
        void PickCut(Ray ray,bool top,Vector2 mouse)
        {
            cutHover=0;
            if(mode!=Mode.Cut && mode!=Mode.Smart || target.plan.cuts==null) return;
            float nearest=hover.Valid?Vector3.Distance(ray.origin,hover.point)+.002f:float.PositiveInfinity;
            var p=target.plan;
            for(int i=p.cuts.Count-1;i>=0;i--)
            {
                var c=p.cuts[i];
                if(c.wall && p.GetWall(c.host).free)continue;
                if(!top && openFrames.Contains(c.id))continue;
                if(top && c.axis!=1) continue;
                var h=p.Host(c);
                bool side=ray.direction[c.axis]<0;
                if(c.depth!=0 && side!=c.positive || Mathf.Abs(ray.direction[c.axis])<.0001f) continue;
                float t=((side?h.Max(c.axis):h.Min(c.axis))*.001f-ray.origin[c.axis])/ray.direction[c.axis];
                if(t<0 || t>=nearest) continue;
                var point=ray.GetPoint(t);
                float u=point[c.U]*1000,v=point[c.V]*1000;
                var handle=CutDrag.Move;
                if(c.id==cutSelection)
                {
                    float best=9*9;
                    for(var grip=CutDrag.Left;grip<=CutDrag.Top;grip++)
                    {
                        var screen=HandleUtility.WorldToGUIPoint(CutGrip(c,h,side,grip));
                        float d=(screen-mouse).sqrMagnitude;
                        if(d<best) { handle=grip; best=d; }
                    }
                }
                if(handle==CutDrag.Move && (u<c.left || u>c.right || v<c.bottom || v>c.top)) continue;
                nearest=t;
                cutHover=c.id; cutHandle=handle;
                hover=new FaceHit{axis=c.axis,block=h,point=point,positive=side};
            }
        }

        bool BeginCut(bool top,bool depthGesture)
        {
            cutSelection=cutHover;
            cutSide=hover.positive;
            if(cutHover!=0)
            {
                initialCut=target.plan.cuts.Find(c=>c.id==cutHover);
                cutDrag=depthGesture && initialCut.shape==Aperture.Rectangle ? CutDrag.Depth:cutHandle;
                return true;
            }
            bool wallHit=hover.Valid && (hover.block.kind==Part.Wall || hover.block.kind==Part.Lintel);
            if(!hover.Solid && !wallHit)
            {
                error=top?"平面里可以挖白盒顶面，开窗请切到三维。":"请从墙面或白盒表面开始拖动。";
                return false;
            }
            if(wallHit && target.plan.GetWall(hover.block.source).free)
            {
                error="请用「门」或「窗」沿弧墙、斜墙开洞并调尺寸。";
                return false;
            }
            if(wallHit && hover.axis!=(target.plan.GetWall(hover.block.source).vertical?0:2))
            {
                error="请在墙的正面或背面拖出窗洞。";
                return false;
            }
            initialCut=new Cutout {shape=nextAperture,host=hover.block.source,wall=wallHit,axis=hover.axis,positive=hover.positive};
            cutDrag=CutDrag.Draw;
            return true;
        }

        static int ThicknessOf(Layout p,Cutout c)
        {
            var b=p.Host(c);
            int thickness=b.Max(c.axis)-b.Min(c.axis);
            if(c.targets!=null && c.targets.Length>1)
                foreach(var box in p.solids)
                    if(c.Affects(box.source)) thickness=Math.Max(thickness,box.Max(c.axis)-box.Min(c.axis));
            return thickness;
        }

        int SnapEdge(float value,Block host,int axis)
        {
            int mm=Mathf.RoundToInt(value*1000);
            int tolerance=Math.Min(grid/2,50);
            if(Math.Abs(mm-host.Min(axis))<=tolerance) return host.Min(axis);
            if(Math.Abs(mm-host.Max(axis))<=tolerance) return host.Max(axis);
            return Snap(value);
        }

        Layout ProposeCut()
        {
            var c=initialCut;
            if(!depthSliding && (Event.current.mousePosition-down).sqrMagnitude<9) return origin;
            int du=Snap(pointer[c.U]-pressed.point[c.U]),dv=Snap(pointer[c.V]-pressed.point[c.V]);
            switch(cutDrag)
            {
                case CutDrag.Draw:
                    var host=origin.Host(c);
                    int a=SnapEdge(pressed.point[c.U],host,c.U),b=SnapEdge(pointer[c.U],host,c.U);
                    int l=SnapEdge(pressed.point[c.V],host,c.V),r=SnapEdge(pointer[c.V],host,c.V);
                    c.left=Math.Min(a,b); c.right=Math.Max(a,b);
                    c.bottom=Math.Min(l,r); c.top=Math.Max(l,r);
                    break;
                case CutDrag.Left: c.left+=du; break;
                case CutDrag.Right: c.right+=du; break;
                case CutDrag.Bottom: c.bottom+=dv; break;
                case CutDrag.Top: c.top+=dv; break;
                case CutDrag.Move: c.Offset(du,dv); break;
                case CutDrag.Depth:
                    int thick=ThicknessOf(origin,c);
                    int offset=Mathf.RoundToInt((down.y-Event.current.mousePosition.y)/3)*10;
                    if(c.depth==0) c.positive=cutSide;
                    if(depthSliding)
                    {
                        float progress=Mathf.InverseLerp(depthTrack.xMin,depthTrack.xMax,Event.current.mousePosition.x);
                        c.depth=progress>=.99f?thick:Mathf.RoundToInt(thick*progress/10)*10;
                    }
                    else c.depth=(c.depth==0?thick:c.depth)+offset;
                    c.depth=Mathf.Clamp(c.depth,10,thick);
                    if(c.depth==thick) c.depth=0;
                    break;
            }
            if(c.id!=0 && c.left==initialCut.left && c.right==initialCut.right && c.bottom==initialCut.bottom &&
                c.top==initialCut.top && c.depth==initialCut.depth) return origin;
            return origin.SetCut(c);
        }

        static string CutSize(Cutout c) =>
            $"{c.Width*.001f:0.###} × {c.Height*.001f:0.###} m   ·   "+(c.depth==0?"贯穿":$"深 {c.depth*.1f:0.#} cm");

        void CutPanel(Cutout c)
        {
            GUILayout.Label(c.wall?"墙上洞口":"白盒洞口",EditorStyles.boldLabel);
            if(CutShapePanel(c)) return;
            EditorGUI.BeginChangeCheck();
            int widthMM=EditorGUILayout.DelayedIntField("宽度 (mm)",c.Width);
            int heightMM=EditorGUILayout.DelayedIntField(c.axis==1?"长度 (mm)":"高度 (mm)",c.Height);
            int sill=c.bottom;
            if(c.axis!=1) sill=EditorGUILayout.DelayedIntField("底边标高 (mm)",sill);
            int depth=c.shape==Aperture.Rectangle?EditorGUILayout.DelayedIntField("深度 (mm，0 贯穿)",c.depth):0;
            if(EditorGUI.EndChangeCheck())
            {
                if(widthMM<10 || heightMM<10 || widthMM>Layout.Limit*2 || heightMM>Layout.Limit*2 ||
                   sill < -Layout.Limit || sill > Layout.Limit)
                {
                    error="洞口宽高至少 10 毫米，请检查输入的尺寸。";
                    SceneView.RepaintAll();
                    return;
                }
                if(c.depth==0 && depth>0) c.positive=cutSide;
                c.depth=depth;
                c.left+=(c.Width-widthMM)/2; c.right=c.left+widthMM;
                c.bottom=sill; c.top=sill+heightMM;
                SafeEdit(()=>target.plan.SetCut(c),"调整洞口");
            }
            GUILayout.Label(c.shape==Aperture.Rectangle?"拖中心移动，拖四边的白点改尺寸。按住 Ctrl 上下拖动调深浅。":
                "异形洞会贯穿墙面。拖中心移动，拖白点改尺寸。",EditorStyles.wordWrappedLabel);
            if(GUILayout.Button("填回洞口",GUILayout.Height(26))) DeleteSelection();
        }
    }
}
