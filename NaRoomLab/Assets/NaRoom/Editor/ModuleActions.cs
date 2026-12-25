using UnityEditor;
using UnityEngine;

namespace NaRoom
{
    public sealed partial class NaRoomWindow
    {
        static string DetailName(Fixture f)
        {
            if(f.Dressed) return "精细装饰";
            switch(f.kind)
            {
                case FixtureKind.Roof:return f.style==0?"金属压边":"立缝屋面";
                case FixtureKind.Beam:return f.style==0?"镂空梁托":"连接件";
                case FixtureKind.Column:return "分层柱头";
                case FixtureKind.Window:return "窗套线";
                case FixtureKind.Door:return "装饰门套";
                default:return "车木栏杆";
            }
        }
        static readonly string[] RoofScopes={"贴合整层","单间连铺"};
        internal void SetRoofScope(int index)
        {
            if(index<0 || (index==1)==roomRoof)return;
            roomRoof=index==1;
            ghost=null;partEdit=null;proposedID=0;previewRoofSource=null;error=null;
            Repaint();SceneView.RepaintAll();
        }
        bool CanRotate=>partID!=0 && (draft.kind==FixtureKind.Stairs || draft.kind==FixtureKind.Beam);
        static float Heading(Fixture f)=>Mathf.Atan2(f.endZ-f.z,f.endX-f.x)*Mathf.Rad2Deg;
        float StartAngle=>Mathf.Round(Heading(draft)*1000f)/1000f;
        static bool CanFlip(Fixture f)=>f.kind==FixtureKind.Roof && f.style!=0 && f.style!=4 ||
            (f.kind==FixtureKind.Stairs || f.kind==FixtureKind.Door) && f.style!=0;
        static bool HasShutter(Fixture f)=>!f.Operable && f.Dressed && f.kind==FixtureKind.Door && f.style!=0;
        static bool HasDetail(Fixture f)=>f.Dressed || f.kind!=FixtureKind.Skirt;
        static bool Detailed(Fixture f)=>!f.plain && (f.detail || f.kind!=FixtureKind.Column && f.kind!=FixtureKind.Stairs);
        static Fixture ToggleDetail(Fixture f)
        {
            f.plain=Detailed(f);
            if(!f.plain && (f.kind==FixtureKind.Stairs || f.kind==FixtureKind.Column))f.detail=true;
            return f;
        }

        void RepeatPart()
        {
            var f=draft;
            ChoosePart((int)f.kind);
            if(f.Frame)
            {
                var p=target.plan.PortalAt(f.anchor);
                span=p.right-p.left;rise=p.top-p.bottom;sill=p.bottom;wrapGlass=false;
            }
            f.id=f.anchor=f.roofScope=f.x=f.z=f.endX=f.endZ=0;
            if(f.Frame && !f.fixedPanel && (f.kind==FixtureKind.Window || f.style>0))
            {
                if(!f.interactive && f.craft==Craft.Kyoto)f.sliding=true;
                f.interactive=true;
            }
            draft=f;
        }

        // Both panels and the scene shortcut edit the same two plan points.
        // A quarter turn is exact even on a skewed stair or an off-grid start.
        void RotatePart()
        {
            var f=draft;
            int dx=f.endX-f.x;
            f.endX=f.x+f.z-f.endZ; f.endZ=f.z+dx;
            RevisePart(f);
        }

        // On a millimetre grid rounding both coordinates independently can
        // shorten a minimum-length flight or accumulate drift over many turns.
        internal static Fixture AtHeading(Fixture source,float degrees)
        {
            if(float.IsNaN(degrees) || float.IsInfinity(degrees) ||
               Mathf.Abs(Mathf.DeltaAngle(Heading(source),degrees))<.00051f)return source;
            var angle=(degrees%360)*Mathf.Deg2Rad;
            int run=source.Run;
            float x=Mathf.Cos(angle)*run,z=Mathf.Sin(angle)*run;
            int dx=Mathf.RoundToInt(x),dz=Mathf.RoundToInt(z);
            float best=float.PositiveInfinity;
            var result=source;
            for(int i=dx-1;i<=dx+1;i++)
            for(int j=dz-1;j<=dz+1;j++)
            {
                float error=(i-x)*(i-x)+(j-z)*(j-z);
                if(error>=best)continue;
                var candidate=source;
                candidate.endX=source.x+i;candidate.endZ=source.z+j;
                if(candidate.Run!=run)continue;
                result=candidate;best=error;
            }
            return result;
        }

        void AimStair(float degrees)
        {
            var f=AtHeading(draft,degrees);
            if(!f.Equals(draft))RevisePart(f);
        }

        void CoverHouse()
        {
            if(target.plan.fixtures.Exists(f=>f.kind==FixtureKind.Roof && f.roofScope!=0 && f.id!=partID))
            {
                error="本层还有其他贴合屋顶。请先移除多余的屋顶，避免重叠。";
                Repaint();return;
            }
            int key=partID;
            if(SafeEdit(()=>target.plan.FitRoof(draft),"贴合整层"))
                FocusPart(key!=0?key:target.plan.fixtures.Find(f=>f.kind==FixtureKind.Roof && f.roofScope<0).id);
        }

        bool ModuleActions(SceneView view,Event e)
        {
            float y=view.camera.pixelHeight/EditorGUIUtility.pixelsPerPoint-94;
            if(y<165) return false;
            int count=1+(draft.kind==FixtureKind.Roof?1:0)+(CanFlip(draft)?1:0)+(HasDetail(draft)?1:0)+(HasShutter(draft)?1:0);
            float left=Mathf.Floor((view.position.width-98*count)*.5f);
            bool Choose(string label,bool on)
            {
                var rect=new Rect(left,y,96,33);
                left+=98;
                bool over=rect.Contains(e.mousePosition);
                if(e.type==EventType.Repaint)
                {
                    Handles.BeginGUI();
                    EditorGUI.DrawRect(rect,Paper);
                    ButtonFace(rect,label,on,over);
                    Handles.EndGUI();
                }
                if(over && e.type==EventType.MouseDown && e.button==0) {e.Use();return true;}
                return false;
            }
            return PartCommands(Choose);
        }

        // Scene toolbar and compact inspector expose the same valid edits.
        bool PartCommands(System.Func<string,bool,bool> choose)
        {
            var f=draft;
            bool roof=f.kind==FixtureKind.Roof;
            if(roof && choose("贴合整层",f.roofScope<0)) {CoverHouse();return true;}
            if(HasShutter(f) && choose(f.shut?"敞开门扇":"合上门扇",false))
            {f.shut=!f.shut;RevisePart(f);return true;}
            if(CanFlip(f) && choose(roof?"旋转屋脊":f.Frame?"反向开门":"反向转弯",f.reverse))
            {f.reverse=!f.reverse;RevisePart(f);return true;}
            if(HasDetail(f) && choose(DetailName(f),Detailed(f)))
            {RevisePart(ToggleDetail(f));return true;}
            if(choose("再放同款",false)) {RepeatPart();return true;}
            return false;
        }
    }
}
