using UnityEngine;

namespace NaRoom
{
    internal sealed partial class FixtureMesh
    {

        // Sweep only the outward-facing strips. Adjacent sections use the
        // same profile at the bend, with no box caps or dark joint cracks.
        void CeramicSpine(Vector3 a,Vector3 b,Vector3 across,bool crown)
        {
            void Band(float w0,float y0,float w1,float y1,int mat,int sign)
            {
                var p=across*(sign*w0)+Up*y0;
                var q=across*(sign*w1)+Up*y1;
                Quad(a+p,b+p,b+q,a+q,a-across*sign-Up*.24f,mat);
            }
            foreach(int k in Signs)
            {
                if(f.plain)
                {
                    Band(.097f,-.024f,0,crown?.19f:.091f,Smoke,k);
                    continue;
                }
                if(!crown)
                {
                    Band(.085f,-.065f,.085f,.071f,Smoke,k);
                    Band(.085f,.071f,.045f,.119f,Chinese?Glaze:Kawara,k);
                    Band(.045f,.119f,0,.132f,Chinese?Glaze:Kawara,k);
                    continue;
                }
                Band(.117f,-.058f,.115f,.105f,Smoke,k);
                Band(.115f,.105f,.092f,.124f,Chinese?Jade:Kawara,k);
                Band(.092f,.124f,.091f,.184f,Chinese?Stone:Kawara,k);
                Band(.091f,.184f,.097f,.218f,Chinese?Glaze:Smoke,k);
                Band(.097f,.218f,.063f,.263f,Chinese?Glaze:Smoke,k);
                Band(.063f,.263f,0,.282f,Chinese?Glaze:Smoke,k);
            }
        }

        void HipRoll(Pitch slope,int sign,float end)
        {
            int n=Eastern?Mathf.RoundToInt(end*(f.plain?6:10)):1;
            for(int k=0;k<n;k++)
            {
                var a=slope.P(sign,end*k/n);var b=slope.P(sign,end*(k+1)/n);
                if(Eastern) CeramicSpine(a,b,Vector3.Cross(Up,b-a).normalized,false);
                else Bar(a+Up*.03f,b+Up*.03f,.164f,.095f,Deco?Gold:Dark);
            }
            if(f.plain)return;
            var foot=slope.P(sign,0);
            if(Chinese)
            {
                var outwards=(foot-slope.P(sign,.08f));outwards.y=0;
                Chiwei(foot,outwards.normalized,.42f);
            }
            if(Japanese) Tube(foot+Up*.005f,foot+Up*.17f,.088f,Smoke,8);
        }

        void Ridge(Pitch p,Vector3 along,float scale)
        {
            float length=p.Width(1)*2;
            int segments=Eastern?(f.plain?6:10):1;
            for(int i=0;i<segments;i++)
            {
                var a=p.P((float)i*2/segments-1,1);var b=p.P((i+1f)*2/segments-1,1);
                if(Eastern)
                {
                    CeramicSpine(a,b,p.inward,true);
                }
                else
                {
                    Bar(a+Up*.042f,b+Up*.042f,.177f,.123f,Deco?Gold:Gothic?Dark:Bronze);
                    Tube(a+Up*.114f,b+Up*.114f,.056f,Deco?Jade:Gothic?Bronze:Stone);
                }
            }
            if(f.plain)
            {
                foreach(int s in Signs) SkyTip(p.P(s,1),along*s,Mathf.Min(scale,length*1.35f));
                return;
            }
            if(Gothic)
            {
                int n=Mathf.Clamp(Mathf.FloorToInt(length/.42f),1,36);
                for(int i=1;i<n;i++)
                {
                    var at=p.P((float)i*2/n-1,1)+Up*.145f;
                    Tube(at,at+Up*.212f,.017f,Bronze,6);
                    Bar(at+Up*.121f-along*.063f,at+Up*.121f+along*.063f,.021f,.024f,Bronze);
                }
            }
            foreach(int s in Signs)
            {
                var end=p.P(s,1);
                float size=Mathf.Min(scale,length*1.35f);
                if(Japanese)
                {
                    float m=.54f*size;
                    var center=end+Up*.034f+along*(s*.053f);
                    Stamp("Onigawara",center,p.inward*m,Up*m,along*(s*m),Smoke);
                    Stamp("OniMask",center,p.inward*m,Up*m,along*(s*m),Kawara);
                }
                else if(Chinese) Chiwei(end,along*s,size);
                else if(Gothic) Pinnacle(end,size*.79f);
                else if(Deco) Box(end+Up*.094f,along*.116f,Up*.223f,p.inward*.24f,Jade);
            }
        }

        // Preserve the skyline at distance without the near ornamental mesh.
        void SkyTip(Vector3 at,Vector3 outwards,float size)
        {
            var w=Vector3.Cross(Up,outwards)*size;
            var d=outwards*size;
            var u=Up*size;
            if(Japanese)
            {
                Box(at+u*.209f,d*.265f,u*.33f,w*.308f,Smoke);
                foreach(int s in Signs)
                {
                    var p=at+w*(s*.119f);
                    Tri(p+u*.29f-w*.054f,p+u*.541f,p+u*.29f+w*.054f,p-d,Kawara);
                    Tri(p+u*.29f-w*.054f,p+u*.541f,p+u*.29f+w*.054f,p+d,Kawara);
                }
            }
            else if(Chinese)
            {
                var a=at-d*.29f+u*.31f;var b=at+d*.35f+u*.56f;
                var c=at+d*.125f+u*.112f;var e=at-d*.245f+u*.06f;
                Prism(a-w*.09f,b-w*.05f,b+w*.05f,a+w*.09f,
                    e-w*.09f,c-w*.08f,c+w*.08f,e+w*.09f,Jade,Glaze);
            }
        }

        // A tapered ceramic fin, swept along the swept-up ridge. Each cross
        // section narrows in depth as well as height towards the forked tip.
        void Chiwei(Vector3 p,Vector3 dir,float scale)
        {
            var side=Vector3.Cross(Up,dir);
            Vector3 At(float u,float v,float d)=>p+(dir*u+Up*v+side*d)*scale;
            int steps=scale<.6f?4:7;
            for(int k=0;k<steps;k++)
            {
                Vector3 V(float t,int s,bool top)
                {
                    float y=.038f+.49f*t*t+(top?.255f*(1-t*t)+.028f:0);
                    return At(-.32f+.67f*t,y,s*(.122f-.081f*t));
                }
                float a=(float)k/steps,b=(k+1f)/steps;
                var t1=V(a,-1,true);var t2=V(a,1,true);var t3=V(b,1,true);var t4=V(b,-1,true);
                var b1=V(a,-1,false);var b2=V(a,1,false);var b3=V(b,1,false);var b4=V(b,-1,false);
                var mid=(t1+t2+t3+t4+b1+b2+b3+b4)/8;
                Quad(t1,t2,t3,t4,mid,Glaze);Quad(b4,b3,b2,b1,mid,Smoke);
                Quad(t1,t4,b4,b1,mid,Jade);Quad(t2,t3,b3,b2,mid,Jade);
                if(k==0) Quad(t1,b1,b2,t2,mid,Jade);
                if(k==steps-1) Quad(t4,t3,b3,b4,mid,Gold);
                var start=(t1+t2)*.5f+Up*.004f;
                var end=(t3+t4)*.5f+Up*.004f;
                var trim=side*.022f*scale;
                Quad(start-trim,start+trim,end+trim,end-trim,mid,Gold);
            }
            if(scale<.6f)return;
            Tube(At(.007f,.197f,-.13f),At(.007f,.197f,.13f),.084f*scale,Glaze,8);
            Tube(At(.007f,.197f,-.135f),At(.007f,.197f,.135f),.044f*scale,Gold,8);
            Bar(At(-.084f,.279f,0),At(-.174f,.431f,0),.081f*scale,.061f*scale,Glaze);
        }

        void Pinnacle(Vector3 at,float scale)
        {
            Vector3 P(float h)=>at+Up*(h*scale);
            int rim=Eastern?Smoke:Dark;
            Tube(P(0),P(.155f),.206f*scale,rim,12);
            Tube(P(.155f),P(.21f),.171f*scale,Gold,12);
            Tube(P(.21f),P(.453f),.074f*scale,rim,12);
            Tube(P(.296f),P(.375f),.123f*scale,Japanese?Kawara:Gold,12);
            for(int i=0;i<10;i++)
            {
                Vector3 Ring(int j)=>P(.443f)+new Vector3(Mathf.Cos(j*Mathf.PI/5),0,Mathf.Sin(j*Mathf.PI/5))*.112f*scale;
                Tri(Ring(i),Ring(i+1),P(.773f),P(.45f),Eastern?Gold:Bronze);
            }
        }
    }
}
