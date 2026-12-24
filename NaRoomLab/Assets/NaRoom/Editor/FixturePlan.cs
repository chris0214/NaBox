using UnityEditor;
using UnityEngine;

namespace NaRoom
{
    public sealed partial class NaRoomWindow
    {
        void DrawFixturePlan(Layout plan,Fixture f,Color edge)
        {
            if(studio && edge==Ink && (f.kind==FixtureKind.Beam || f.kind==FixtureKind.Column)
                && f.elevation+f.height<=0)return;
            var a=Pos(f.x,f.z); var b=Pos(f.endX,f.endZ);
            var dir=(b-a).normalized;
            var side=Vector3.Cross(Vector3.up,dir)*(f.reverse?-1:1);
            float w=f.width*.001f;
            var fill=new Color(.99f,.83f,.62f,.93f);
            void Strip(Vector3 u,Vector3 v,Vector3 half)
            {
                Handles.color=Color.white;
                Handles.DrawSolidRectangleWithOutline(new[]{u-half,u+half,v+half,v-half},fill,edge);
                Handles.color=edge;
            }
            Handles.color=edge;
            if(f.Frame)
            {
                var p=plan.PortalAt(f.anchor);
                if(p.path.free){PortalPlan(p,f,edge);return;}
                var normal=p.vertical?Vector3.right:Vector3.forward;
                var along=p.vertical?Vector3.forward:Vector3.right;
                var start=normal*(p.line*.001f)+along*(p.left*.001f);
                var end=start+along*((p.right-p.left)*.001f);
                if(f.kind==FixtureKind.Window)
                {
                    var band=normal*(p.thickness*.0005f);
                    fill=studio?new Color(.83f,.94f,.97f):new Color(.49f,.89f,.98f);
                    Strip(start,end,band);
                    if(studio)Handles.DrawLine(start,end,1.4f);
                    for(int i=1;i<f.count;i++)
                    {
                        var q=Vector3.Lerp(start,end,i/(float)f.count);
                        Handles.DrawLine(q-band,q+band,2);
                    }
                    return;
                }
                if(f.style==0)
                {
                    if(studio)Handles.DrawDottedLine(start,end,4);
                    return;
                }
                if(f.DoorClosed) { Strip(start,end,normal*.026f);if(!studio || f.craft==Craft.Kyoto)return; }
                if(f.craft==Craft.Kyoto)
                {
                    var shift=normal*(p.thickness*.0005f+.10f)*(f.reverse?-1:1);
                    var span=(end-start)/f.style;
                    Strip(start+shift,start+shift-span,normal*.025f);
                    if(f.style==2) Strip(end+shift,end+shift+span,normal*.025f);
                    return;
                }
                var open=normal*((end-start).magnitude/f.style*(f.reverse?-1:1));
                float angle=(p.vertical?-90:90)*(f.reverse?-1:1);
                bool selectedDoor=studio && (f.id==partID || edge==Warm);
                void Swing(Vector3 hinge,float turn)
                {
                    var axis=open.normalized;
                    if(selectedDoor)
                    {
                        Handles.color=new Color(.98f,.52f,.06f,.26f);
                        Handles.DrawSolidArc(hinge,Vector3.up,axis,turn,open.magnitude);
                        Handles.color=new Color(.82f,.31f,.02f);
                        var pt=hinge+open;
                        var arrow=axis*Mathf.Min(.13f,open.magnitude*.2f);
                        var wing=along*arrow.magnitude*.55f;
                        Handles.DrawAAPolyLine(3,pt-arrow+wing,pt,pt-arrow-wing);
                    }
                    Handles.DrawLine(hinge,hinge+open,selectedDoor?4:2);
                    Handles.DrawWireArc(hinge,Vector3.up,axis,turn,open.magnitude);
                }
                Swing(start,angle);
                if(f.style==2)Swing(end,-angle);
                Handles.color=edge;
            }
            else if(f.kind==FixtureKind.Skirt)
            {
                if(studio && edge==Ink)return;
                if(edge==Ink) Handles.color=new Color(.68f,.4f,.16f);
                foreach(var s in plan.Skirting(f))
                {
                    if(s.wall.free){Handles.DrawAAPolyLine(2,Course(s.wall,s.a,s.b,(Layout.Half*.001f+w*.5f)*s.side));continue;}
                    var off=(s.wall.vertical?Vector3.right:Vector3.forward)*((Layout.Half*.001f+w*.5f)*s.side);
                    Handles.DrawLine(At(s.wall,s.a)+off,At(s.wall,s.b)+off,2);
                }
            }
            else if(f.kind==FixtureKind.Column)
            {
                if(f.style!=1) Strip(a-Vector3.forward*w*.5f,a+Vector3.forward*w*.5f,Vector3.right*w*.5f);
                else
                {
                    Handles.color=fill; Handles.DrawSolidDisc(a,Vector3.up,w/2);
                    Handles.color=edge; Handles.DrawWireDisc(a,Vector3.up,w/2);
                }
            }
            else if(f.kind==FixtureKind.Beam)
            {
                if(studio && edge==Ink && f.elevation>=1800)
                {
                    Handles.color=new Color(.27f,.37f,.42f,.48f);
                    Handles.DrawDottedLine(a,b,6);
                    return;
                }
                fill=new Color(.77f,.51f,.28f,.44f);
                Strip(a,b,side*w*.5f);
            }
            else if(f.kind==FixtureKind.Roof)
            {
                if(hideRoof) return;
                if(edge==Ink) Handles.color=new Color(.17f,.64f,.68f,.85f);
                if(plan.UsesRoofContour(f))
                {
                    foreach(var ring in plan.RoofContours(f,FixtureMesh.Eaves(f)))
                    {
                        for(int i=0;i<ring.Length;i++)
                            Handles.DrawDottedLine(ToScene(ring[i]),ToScene(ring[(i+1)%ring.Length]),4);
                    }
                    return;
                }
                foreach(var group in RoofNet.Islands(plan.RoofBays(f),FixtureMesh.Eaves(f)))
                {
                    if(group.bays.Count==1)
                    {
                        var pad=new Vector3(1,0,1)*(.001f*group.eave);
                        var bay=group.bays[0];
                        var min=Pos(bay.x0,bay.z0)-pad;var max=Pos(bay.x1,bay.z1)+pad;
                        var x=new Vector3(max.x,0,min.z); var z=new Vector3(min.x,0,max.z);
                        Handles.DrawDottedLines(new[]{min,x,x,max,max,z,z,min},4f);
                        continue;
                    }
                    var net=new RoofNet(group,f,false);
                    Vector3 AtPlan(Vector2 pt)
                    {
                        var p=net.World(pt);return new Vector3(p.x,0,p.y);
                    }
                    foreach(var border in net.outline)
                        Handles.DrawDottedLine(AtPlan(border.At(0)),AtPlan(border.At(1)),4f);
                    foreach(var s in net.seams)
                        Handles.DrawLine(AtPlan(s.a),AtPlan(s.b));
                }
            }
            else if(f.kind==FixtureKind.Stairs)
            {
                if(f.style==3)
                {
                    float radius=(b-a).magnitude,inner=Mathf.Max(.105f,radius-w);
                    Handles.DrawWireDisc(a,Vector3.up,radius);Handles.DrawWireDisc(a,Vector3.up,inner);
                    for(int i=0;i<f.Steps;i++)
                    {
                        float t=2*Mathf.PI*i/f.Steps;
                        var r=dir*Mathf.Cos(t)+side*Mathf.Sin(t);
                        Handles.DrawLine(a+r*inner,a+r*radius);
                    }
                    return;
                }
                void Flight(Vector3 u,Vector3 v,int steps)
                {
                    var across=Vector3.Cross(Vector3.up,(v-u).normalized)*w*.5f;
                    Strip(u,v,across);
                    for(int i=1;i<steps;i++)
                    {
                        var pt=Vector3.Lerp(u,v,i/(float)steps);
                        Handles.DrawLine(pt-across,pt+across);
                    }
                }
                if(f.style==0) {Flight(a,b,f.Steps);return;}
                Flight(a,b,f.Steps/2);
                var gap=f.style==2?w+.12f:0;
                var mid=b+side*(gap*.5f);
                Strip(mid,mid+dir*w,side*((w+gap)*.5f));
                var turn=b+(dir+side)*(w*.5f);
                if(f.style==1) Flight(turn,turn+side*(b-a).magnitude,f.Steps-f.Steps/2);
                else Flight(b+side*gap,a+side*gap,f.Steps-f.Steps/2);
            }
        }
    }
}
