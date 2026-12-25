using UnityEditor;
using UnityEngine;

namespace NaRoom
{
    public sealed partial class NaRoomWindow
    {
        Craft nextCraft;
        static readonly string[] CraftNames={"原版","江南","和风","欧式古典","哥特","装饰艺术"};
        static readonly string[] Orders={"科林斯柱","爱奥尼柱","竖纹柱"};
        static readonly string[] JiangnanRoof={"平顶","单坡","悬山顶","庑殿顶","攒尖顶"};
        static readonly string[] KyotoRoof={"平顶","单坡","切妻顶","入母屋顶","方形顶"};
        static readonly string[] Posts={"方柱","圆柱","八角柱"};
        static readonly string[] Screens={"门套","单推门","双推门"};
        static readonly string[] StoneWindows={"石拱窗","双格窗","格栅窗","落地窗"};
        static readonly Color32[] Swatches={
            new Color32(171,157,136,255),new Color32(198,65,47,255),new Color32(211,156,94,255),
            new Color32(222,202,160,255),new Color32(91,109,186,255),new Color32(31,157,135,255)
        };
        static string[] Profiles(Fixture f)
        {
            if(f.kind==FixtureKind.Column && f.Dressed) return f.craft==Craft.Classical?Orders:Posts;
            if(f.kind==FixtureKind.Roof && f.craft==Craft.Jiangnan) return JiangnanRoof;
            if(f.kind==FixtureKind.Roof && f.craft==Craft.Kyoto) return KyotoRoof;
            if(f.kind==FixtureKind.Window && f.craft==Craft.Classical) return StoneWindows;
            if(f.kind==FixtureKind.Door && f.craft==Craft.Kyoto) return Screens;
            return Styles[(int)f.kind];
        }
        void SelectCraft(Craft style)
        {
            var f=draft;
            nextCraft=style;
            if(style==f.craft) return;
            bool newWork=f.id==0 && f.craft==Craft.Original;
            f.craft=style;
            if(f.Frame && f.id==0)f.sliding=style==Craft.Kyoto;
            if(newWork && f.kind==FixtureKind.Roof && (style==Craft.Jiangnan || style==Craft.Kyoto))
            {
                if(f.overhang==250) f.overhang=style==Craft.Jiangnan?660:720;
                if(f.style==2 && f.height==1400) {f.style=3;f.height=1900;}
            }
            if(newWork && f.kind==FixtureKind.Skirt) f.style=1;
            if(style==Craft.Original) f.shut=false;
            RevisePart(f);
        }
        internal void DressAll(Craft style)
        {
            int id=partID;
            if(SafeEdit(()=>target.plan.DressBuilding(style),"整栋更换建筑风格"))
            {
                nextCraft=style;
                if(id!=0) FocusPart(id);
                else {draft.craft=style;ghost=null;partEdit=null;}
            }
        }
        internal static Rect CraftCell(int i)=>new Rect(49,151+34*i,100,33);
        bool CraftBar(SceneView view,Event e)
        {
            if(view.position.width<790 || view.camera.pixelHeight/EditorGUIUtility.pixelsPerPoint<477) return false;
            for(int i=0;i<CraftNames.Length;i++)
            {
                var r=CraftCell(i);
                bool over=r.Contains(e.mousePosition);
                if(e.type==EventType.Repaint)
                {
                    Handles.BeginGUI();
                    EditorGUI.DrawRect(r,Paper);
                    ButtonFace(r,CraftNames[i],i==(int)draft.craft,over);
                    EditorGUI.DrawRect(new Rect(r.x+7,r.y+8,4,17),Swatches[i]);
                    Handles.EndGUI();
                }
                if(!over) continue;
                if(e.type==EventType.MouseMove) {view.Repaint();return true;}
                if(e.type==EventType.MouseDown && e.button==0)
                {
                    e.Use();SelectCraft((Craft)i);return true;
                }
            }
            return false;
        }
    }
}
