using System.Linq;
using UnityEditor;
using UnityEngine;

namespace NaRoom
{
    public sealed partial class NaRoomWindow
    {
        void DrawCuts(SceneView view,Layout plan,bool top)
        {
            if(plan.cuts==null) return;
            bool active=dragging && gesture==Mode.Cut;
            if(active && error!=null && cutDrag==CutDrag.Draw)
            {
                int u=initialCut.U;
                var a=pressed.point; var b=pointer;
                a[u]=pointer[u]; b[u]=pressed.point[u];
                Handles.color=Color.white;
                Handles.DrawSolidRectangleWithOutline(new[]{pressed.point,a,pointer,b},new Color(1,.2f,.18f,.18f),Bad);
                return;
            }
            int current=active && initialCut.id==0 && preview!=null && preview!=origin ? preview.cuts.Last().id:cutSelection;
            foreach(var c in plan.cuts)
            {
                if(!top && openFrames.Contains(c.id))continue;
                bool chosen=c.id==current;
                if(top && c.axis!=1)
                {
                    if(!c.wall) continue;
                    var w=plan.GetWall(c.host);
                    Handles.color=new Color(.10f,.78f,.91f);
                    Handles.DrawAAPolyLine(4,Course(w,c.left,c.right));
                    foreach(int along in new[]{c.left,c.right})
                    {
                        var d=WallNormal(w,along)*.1f;
                        Handles.DrawAAPolyLine(2,At(w,along)-d,At(w,along)+d);
                    }
                    continue;
                }
                if(!chosen && (active || c.id!=cutHover)) continue;
                var host=plan.Host(c);
                bool side=c.positive;
                if(c.depth==0)
                {
                    var dir=view.camera.orthographic?SheetDir(view.camera.transform.forward):
                        BoundsOf(host).center-SiteLocal(view.camera.transform.position);
                    side=dir[c.axis]<0;
                }
                if(chosen && !active) cutSide=side;
                Color stroke=active && error!=null?Bad:chosen?Accent:Warm;
                foreach(int id in c.targets)
                {
                    var b=c.wall?host:plan.Solid(id);
                    var volume=c.Volume(b);
                    volume.Set(c.U,false,Mathf.Max(c.left,b.Min(c.U)));
                    volume.Set(c.U,true,Mathf.Min(c.right,b.Max(c.U)));
                    volume.Set(c.V,false,Mathf.Max(c.bottom,b.Min(c.V)));
                    volume.Set(c.V,true,Mathf.Min(c.top,b.Max(c.V)));
                    var bounds=BoundsOf(volume);
                    Handles.color=stroke;
                    if(c.shape!=Aperture.Rectangle)
                    {
                        var loop=ProfileMesh.Contour(c).Select(p=>FacePoint(c,b,side,c.left+p.x*c.Width,c.bottom+p.y*c.Height)).ToList();
                        loop.Add(loop[0]);Handles.DrawAAPolyLine(4,loop.ToArray());
                        continue;
                    }
                    if(!top && (active || c.depth!=0)) Handles.DrawWireCube(bounds.center,bounds.size);
                    if(active) PaintFace(volume,c.axis,side,stroke);
                    else
                    {
                        var a=FacePoint(c,b,side,volume.Min(c.U),volume.Min(c.V));
                        var d=FacePoint(c,b,side,volume.Max(c.U),volume.Max(c.V));
                        var r=a; r[c.U]=d[c.U];
                        var t=d; t[c.U]=a[c.U];
                        Handles.DrawAAPolyLine(4,a,r,d,t,a);
                    }
                }
                if(!chosen || active) continue;
                Handles.BeginGUI();
                try
                {
                    for(var grip=CutDrag.Move;grip<=CutDrag.Top;grip++)
                    {
                        var point=HandleUtility.WorldToGUIPoint(CutGrip(c,host,side,grip));
                        float r=grip==CutDrag.Move?7:5;
                        EditorGUI.DrawRect(new Rect(point.x-r-1,point.y-r-1,2*r+2,2*r+2),Ink);
                        EditorGUI.DrawRect(new Rect(point.x-r,point.y-r,2*r,2*r),
                            cutHover==c.id && cutHandle==grip?Warm:grip==CutDrag.Move?Accent:Color.white);
                    }
                }
                finally { Handles.EndGUI(); }
            }
        }

        // The two large actions stay in the Scene view even when the inspector is hidden.
        bool CutBar(float w,float h,Event e,int id)
        {
            if(cutSelection==0 || dragging && !depthSliding || roam || error!=null) return false;
            var p=depthSliding && preview!=null?preview:target.plan;
            var c=p.cuts.Find(k=>k.id==cutSelection);
            if(c.id==0) return false;
            bool curved=c.shape!=Aperture.Rectangle;
            float width=Mathf.Min(w-28,456);
            bool small=width<350;
            var strip=new Rect((w-width)*.5f,h-50,width,38);
            var heal=new Rect(strip.xMax-62,strip.y+4,58,30);
            var toggle=new Rect(heal.x-76,heal.y,72,30);
            var slider=new Rect(small?strip.x+6:strip.x+161,strip.y+3,toggle.x-(small?strip.x+12:strip.x+170),32);
            var mouse=e.mousePosition;
            if(e.type==EventType.Repaint)
            {
                Handles.BeginGUI();
                try
                {
                    Card(strip,Ink);
                    if(!small) DrawText(new Rect(strip.x,strip.y,160,38),$"{c.Width*.001f:0.###} × {c.Height*.001f:0.###} m",Caption);
                    if(curved)
                    {
                        var label=new Rect(slider.x,slider.y,toggle.xMax-slider.x,slider.height);
                        DrawText(label,small?"异形贯穿洞":"拖中心移动  ·  拖白点缩放",Caption);
                    }
                    else
                    {
                        float progress=c.depth==0?1f:(float)c.depth/ThicknessOf(p,c);
                        var track=new Rect(slider.x,slider.y+25,slider.width,3);
                        EditorGUI.DrawRect(track,Divider);
                        EditorGUI.DrawRect(new Rect(track.x,track.y,progress*track.width,3),Accent);
                        EditorGUI.DrawRect(new Rect(track.x+progress*track.width-4,track.y-3,8,9),Color.white);
                        string value=c.depth==0?"贯穿":$"{c.depth*.1f:0.#} cm";
                        DrawText(new Rect(slider.x,slider.y,slider.width,20),slider.width>106?"深度  "+value:value,Caption);
                        if(!small && h>=360)
                        {
                            var help=new Rect(strip.center.x-162,strip.y-31,324,28);
                            Card(help,Ink);
                            DrawText(help,"拖中心移动    ·    拖白点改大小    ·    拖滑块调深度",TipText);
                        }
                        EditorGUI.DrawRect(toggle,toggle.Contains(mouse)?HoverFill:Paper);
                        DrawText(toggle,c.depth==0?"改凹槽":"改贯穿",ToolText);
                    }
                    EditorGUI.DrawRect(heal,heal.Contains(mouse)?HoverFill:Paper);
                    DrawText(heal,"填回",ToolText);
                }
                finally { Handles.EndGUI(); }
                return true;
            }
            if(dragging || !strip.Contains(mouse)) return false;
            if(e.type==EventType.MouseMove) { cutHover=0; hover=default; SceneView.RepaintAll(); return true; }
            if(e.type!=EventType.MouseDown || e.button!=0) return false;
            if(!curved && slider.Contains(mouse) && GUIUtility.hotControl==0)
            {
                initialCut=c; depthTrack=slider; depthSliding=true;
                gesture=Mode.Cut; cutDrag=CutDrag.Depth;
                origin=target.plan; dragging=true; hot=id; GUIUtility.hotControl=id;
                down=mouse;
                preview=origin;
            }
            else if(heal.Contains(mouse)) DeleteSelection();
            else if(!curved && toggle.Contains(mouse))
            {
                if(c.depth==0)
                {
                    int thickness=ThicknessOf(target.plan,c);
                    c.depth=Mathf.Clamp(thickness/2,10,100);
                    c.positive=cutSide;
                }
                else c.depth=0;
                SafeEdit(()=>target.plan.SetCut(c),"调整洞深");
            }
            e.Use(); Repaint(); SceneView.RepaintAll();
            return true;
        }
    }
}
