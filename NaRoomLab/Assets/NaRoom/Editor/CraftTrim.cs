using UnityEngine;
using System.Linq;

namespace NaRoom
{
    internal sealed partial class FixtureMesh
    {
        // Sweep each sloped step from its lower reveal to its upper one.
        // The backing stays flat against the wall. Mitres meet on the bisector.
        void StyledSkirt(Layout layout)
        {
            var segments=layout.Skirting(f).ToList();
            float h=f.height*.001f,t=f.width*.001f;
            int field=!f.Dressed?(f.style==0?Trim:Cedar):Japanese?Cedar:Chinese?Plum:Gothic?Nut:Deco?Jade:Stone;
            int stripe=Japanese?Nut:Chinese?Jade:Gothic?Black:Deco?Gold:Trim;
            foreach(var s in segments)
            {
                var w=s.wall;
                bool sweep=layout.HasShapes;
                var x=w.vertical?Vector3.forward:Vector3.right;
                var normal=(w.vertical?Vector3.right:Vector3.forward)*s.side;
                var line=(w.vertical?Vector3.right:Vector3.forward)*(w.line*.001f)+normal*(Layout.Half*.001f);
                var a=line+x*(s.a*.001f);var b=line+x*(s.b*.001f);
                bool Corner(Vector3 pt,int sign)
                {
                    foreach(var o in segments)
                    {
                        if(o.wall.vertical==w.vertical || o.side!=sign) continue;
                        bool z=o.wall.vertical;
                        float across=(o.wall.line+Layout.Half*o.side)*.001f;
                        if(Mathf.Abs((z?pt.x:pt.z)-across)>.0002f) continue;
                        float q=(z?pt.z:pt.x)*1000;
                        if(Mathf.Abs(o.a-q)<.2f || Mathf.Abs(o.b-q)<.2f) return true;
                    }
                    return false;
                }
                int left=sweep?0:Corner(a,1)?1:Corner(a,-1)?-1:0;
                int right=sweep?0:Corner(b,-1)?-1:Corner(b,1)?1:0;
                float length=(b-a).magnitude;
                bool housedA=false,housedB=false;
                float cutA=left==0?TrimStop(layout,w,s.a,true,f.height,out housedA):0;
                float cutB=right==0?TrimStop(layout,w,s.b,false,f.height,out housedB):0;
                bool capA=left==0 && (!housedA || t>.022f || !Rich);
                bool capB=right==0 && (!housedB || t>.022f || !Rich);
                if(length-cutA-cutB<.002f)continue;
                a+=x*cutA;b-=x*cutB;
                float width=Mathf.Min(t,(b-a).magnitude*.36f);
                int steps=Mathf.Max(1,Mathf.CeilToInt(w.Steps*(s.b-s.a)/(float)w.Length));
                int segment=0;
                var wall=w;
                if(sweep)
                {
                    if(s.a==w.a)capA=false;
                    if(s.b==w.b)capB=false;
                }
                double Station(int i)=>s.a+1000*cutA+((s.b-s.a)-1000*(cutA+cutB))*i/steps;
                Vector3 V(bool end,float depth,float y)
                {
                    if(sweep)
                    {
                        int i=segment+(end?1:0);
                        double station=Station(i);
                        double off=Layout.Half+1000*depth;
                        var point=i==0 && s.a==wall.a || i==steps && s.b==wall.b
                            ?layout.Seam(wall,i==0,wall.vertical?-s.side:s.side,off)
                            :wall.OnWall(station,off*s.side);
                        return new Vector3((float)point.x*.001f,y,(float)point.z*.001f);
                    }
                    float offset=(end?right:left)*depth;
                    return (end?b:a)+x*offset+normal*depth+Up*y;
                }

                Grain(x,line,w.id);
                // Sweep only the exposed profile. Shared steps have no internal
                // coplanar caps. At an inside or outside mitre the next run
                // supplies the other half. Free ends receive a return.
                float last=0,prior=0,profile=0;
                void Strip(float y,float lower,float upper,int mat)
                {
                    float next=profile+Mathf.Sqrt((y-last)*(y-last)+(upper-lower)*(upper-lower));
                    int slot=SurfaceSlot(mat);
                    bool metal=slot==MillBrass || slot==MillGraphite;
                    for(segment=0;segment<steps;segment++)
                    {
                        if(sweep)
                        {
                            var tangent=w.Direction(((s.a-w.a)+(s.b-s.a)*(segment+.5)/steps)/w.Length);
                            x=new Vector3((float)tangent.x,0,(float)tangent.z);
                            normal=(w.vertical?Vector3.right:new Vector3(-x.z,0,x.x))*s.side;
                            Grain(x,V(false,0,0),w.id);
                        }
                        var la=V(false,lower,last);var lb=V(true,lower,last);
                        var ua=V(false,upper,y);var ub=V(true,upper,y);
                        Vector3 outward=normal*(y-last)+Up*(lower-upper);
                        int first=points.Count;
                        Quad(la,lb,ub,ua,(la+lb+ub+ua)*.25f-outward,mat);
                        // One continuous roll of veneer. Each chord used to
                        // restart the wood grain and create a hard light seam.
                        if(joinery && w.free)
                        for(int i=first;i<points.Count;i++)
                        {
                            var p=points[i];
                            double station=Station(segment+(p.Equals(lb)||p.Equals(ub)?1:0));
                            float along=(float)station*.001f;
                            float across=p.Equals(ua)||p.Equals(ub)?next:profile;
                            uv[i]=phase+(metal?new Vector2(along,5*across):new Vector2(.79f*across,.58f*along));
                            if(w.bow==0)continue;
                            var dir=w.Direction((station-w.a)/w.Length).Left;
                            var face=new Vector3((float)dir.x,0,(float)dir.z)*s.side;
                            if(polished==null)polished=new System.Collections.Generic.List<(int,Vector3)>();
                            polished.Add((i,(face*(y-last)+Up*(lower-upper)).normalized));
                        }
                        if(y>last)
                        {
                            var middle=sweep?(la+lb)*.5f:(a+b)*.5f;
                            if(capA && segment==0)Quad(V(false,0,last),la,ua,V(false,0,y),middle,mat);
                            if(capB && segment==steps-1)Quad(V(true,0,last),lb,ub,V(true,0,y),middle,mat);
                        }
                    }
                    last=y;prior=upper;profile=next;
                }
                void Step(float top,float lower,float upper,int mat)
                {
                    top*=h;lower*=width;upper*=width;
                    if(Mathf.Abs(prior-lower)>.00001f)Strip(last,prior,lower,mat);
                    Strip(top,lower,upper,mat);
                }
                if(!Rich)
                {
                    Step(1,1,1,field);Strip(h,prior,0,field);
                    continue;
                }
                if(!f.Dressed)
                {
                    // A recessed toe, a small quirk and a round-over catch
                    // side light without stacking separate decoration meshes.
                    Step(.043f,.74f,.74f,field);
                    Step(.075f,.74f,1,field);
                    Step(.712f,1,1,field);
                    Step(.751f,1,.83f,field);
                    Step(.775f,.83f,.78f,field);
                    Step(.811f,.78f,.78f,f.style==1?Brass:field);
                    Step(.838f,.78f,.95f,field);
                    Step(.882f,.95f,1.025f,field);
                    Step(.943f,1.025f,.982f,field);
                    Step(.986f,.982f,.81f,field);
                    Step(1,.81f,.625f,field);
                    Strip(h,prior,0,field);
                    continue;
                }
                Step(.095f,1.19f,1.19f,Japanese?Black:field);
                Step(.16f,1.19f,1,field);
                if(f.style==0)
                {
                    Step(.86f,1,1,field);
                    Step(.915f,1,1.03f,stripe);
                    Step(1,1.03f,.55f,field);
                }
                else if(Japanese)
                {
                    Step(.72f,1,1,field);Step(.81f,1,.79f,Nut);
                    Step(.9f,.79f,1.03f,Black);Step(1,1.08f,.88f,Cedar);
                }
                else if(Deco)
                {
                    Step(.23f,1,1,Gold);Step(.61f,1,1,Jade);Step(.70f,1.1f,1.1f,Gold);
                    Step(.84f,.81f,.81f,Black);Step(.94f,.68f,.68f,Jade);Step(1,.7f,.7f,Gold);
                }
                else if(Chinese)
                {
                    Step(.25f,1.02f,1.02f,Gold);Step(.63f,1,1,Plum);Step(.78f,1.01f,1.11f,Jade);
                    Step(.83f,1.13f,1.14f,Gold);Step(.95f,1.17f,1.17f,Red);Step(1,1.17f,.79f,Plum);
                }
                else
                {
                    Step(.56f,1,1,field);Step(.63f,1.05f,1.05f,Gothic?Bronze:stripe);
                    Step(.69f,1,.82f,field);Step(.74f,.82f,.736f,field);
                    Step(.8f,.736f,.68f,field);Step(.84f,.68f,.713f,field);
                    Step(.88f,.713f,.85f,field);Step(.923f,.85f,1.12f,field);
                    Step(.96f,1.12f,1.12f,Gothic?Bronze:stripe);Step(1,1.12f,.8f,field);
                }
                Strip(h,prior,0,field);
            }
        }

        void StyledBeam(Layout plan)
        {
            var x=(finish-start).normalized;var n=Vector3.Cross(Up,x);
            float run=(finish-start).magnitude,w=f.width*.001f,h=f.height*.001f;
            int wood=EaveWood,accent=Japanese?Black:Gothic?Bronze:Gold;
            if(f.style==1) wood=Deco?Bronze:Gothic?Black:Dark;
            int band=Chinese?Jade:Japanese?Black:Gothic?Black:Deco?Bronze:Trim;
            void Section(float y,float height,float width,int mat)
                =>Box((start+finish)*.5f+Up*h*y,x*run,Up*h*height,n*w*width,mat);
            if(!Rich) {Section(.5f,1,1,wood);return;}
            Section(.485f,.68f,f.style==1?.54f:1,wood);
            Section(.925f,.15f,1.19f,wood);
            Section(.8375f,.056f,1.22f,accent);
            Section(.07f,.14f,1.16f,band);
            Section(.162f,.057f,1.08f,accent);
            if(f.style==1) {KneeBraces(plan,w,h);return;}
            var p=new Panel(this,(start+finish)*.5f,x,n);
            float unit=Mathf.Min(h,w*1.4f,run*.23f);
            float endBand=Mathf.Min(.78f*unit,run*.18f);
            foreach(int s in Signs)
            {
                float u=s*(run*.5f-endBand*.55f);
                p.Block(u,h*.5f,endBand*.74f,h*.66f,w*1.045f,band);
                foreach(int j in Signs)
                    p.Block(u+j*endBand*.36f,h*.5f,endBand*.069f,h*.69f,w*1.09f,accent);
                p.Disc(u,h*.5f,unit*.141f,w*1.1f,accent,0,8);
                p.Disc(u,h*.5f,unit*.078f,w*1.14f,band,0,8);
                if(Chinese)
                {
                    for(int i=0;i<3;i++)
                    {
                        float at=u-s*endBand*(.67f+i*.45f);
                        p.Line(at,h*.29f,at-s*.18f*endBand,h*.5f,unit*.064f,w*1.045f,Gold);
                        p.Line(at,h*.71f,at-s*.18f*endBand,h*.5f,unit*.064f,w*1.045f,Gold);
                    }
                }
            }
            if(Chinese || Deco)
            {
                int count=Mathf.Clamp(Mathf.RoundToInt(run/(4.9f*unit)),1,15);
                float span=(run-2.55f*endBand)/count;
                for(int i=0;i<count;i++)
                {
                    float u=span*(i+.5f-count*.5f);
                    foreach(int s in Signs) foreach(int j in Signs)
                        p.Line(u+s*span*.324f,h*.5f,u,h*.5f+unit*.226f*j,unit*.046f,w*1.043f,accent);
                    p.Disc(u,h*.5f,unit*.153f,w*1.061f,band,0,8);
                    p.Disc(u,h*.5f,unit*.081f,w*1.085f,Gold,0,8);
                }
            }
            else if(!Gothic && !Japanese)
            {
                int teeth=Mathf.Clamp(Mathf.RoundToInt(run/(.51f*unit)),3,70);
                for(int i=0;i<teeth;i++) p.Block(run*((i+.5f)/teeth-.5f),h*.729f,
                    run*.55f/teeth,h*.16f,w*1.133f,Stone);
            }
            else if(Japanese) Section(.69f,.041f,1.016f,Cedar);
            if(!Eastern) {KneeBraces(plan,w,h);return;}

            foreach(var col in plan.fixtures)
            {
                if(col.kind!=FixtureKind.Column || col.elevation>=f.elevation ||
                    Mathf.Abs(col.elevation+col.height-f.elevation)>Mathf.Max(24,f.height)) continue;
                var offset=new Vector3(col.x-f.x,0,col.z-f.z)*.001f;
                float u=Vector3.Dot(x,offset),r=col.width*.0005f;
                if(Mathf.Abs(Vector3.Dot(n,offset))>r || u<-.01f || u>run+.01f) continue;
                foreach(int s in Signs)
                {
                    float length=Mathf.Min((s<0?u:run-u)-r,unit*2.12f,(f.elevation-col.elevation)*.001f);
                    if(length<.17f) continue;
                    var root=start+x*(u+s*r);
                    var end=root+x*(s*length);
                    // Curved, tapering underside with a tenoned bearing at the tip.
                    Vector3 Lower(float t)=>Vector3.Lerp(root,end,t)-Up*length*(.11f+.61f*(1-t)*(1-t));
                    for(int i=0;i<8;i++)
                    {
                        float a=i*.125f,b=(i+1)*.125f;
                        var A=Vector3.Lerp(root,end,a);var B=Vector3.Lerp(root,end,b);
                        var C=Lower(a);var D=Lower(b);var side=n*(w*.32f);
                        Prism(A-side,B-side,B+side,A+side,C-side,D-side,D+side,C+side,wood);
                        Bar(C,D,w*.692f,unit*.081f,band);
                    }
                    Box(end-Up*length*.061f,x*unit*.23f,Up*length*.146f,n*w*.825f,band);
                }
            }
        }
    }
}
