using UnityEngine;

namespace NaRoom
{
    internal sealed partial class FixtureMesh
    {
        void Staircase()
        {
            if(wire==null) ramp=new FixtureMesh(f);
            int steps=f.Steps;
            float h=f.height*.001f, w=f.width*.001f;
            var forward=(finish-start).normalized;
            var right=Vector3.Cross(Up,forward)*(f.reverse?-1:1);
            if(f.style==3)
            {
                float radius=(finish-start).magnitude;
                float inner=Mathf.Max(.105f,radius-w);
                Tube(start,start+Up*(h+.92f),.098f,f.Dressed?FrameMat:Dark,24);
                ramp?.Tube(start,start+Up*(h+.92f),.098f,Dark,16);
                Vector3 Dir(int i)
                {
                    float a=i*(2*Mathf.PI/steps);
                    return forward*Mathf.Cos(a)+right*Mathf.Sin(a);
                }
                for(int i=0;i<steps;i++)
                {
                    var a=Dir(i); var b=Dir(i+1);
                    float y0=i*h/steps, y1=(i+1)*h/steps;
                    var p=start+Up*y1;
                    Slab(p+a*inner,p+a*radius,p+b*radius,p+b*inner,Mathf.Min(.074f,(y1-y0)*.65f),Tread);
                    if(f.Dressed && Rich)
                    {
                        float r0=inner+(radius-inner)*.2f,r1=radius-(radius-inner)*.2f;
                        if(f.craft==Craft.Classical)
                        {
                            var at=p+Up*.006f;
                            Slab(at+a*r0,at+a*r1,at+b*r1,at+b*r0,.007f,Runner);
                        }
                        Bar(p+a*inner-Up*.007f,p+a*radius-Up*.007f,.018f,.015f,Nose);
                    }
                    // A helical surface isn't planar. A single diagonal from the
                    // post to the rim creates a steep wedge across the walking line.
                    // Subdivide radially and angularly, without internal vertical faces.
                    var q=start+Up*y0;
                    int rings=Mathf.Clamp(Mathf.CeilToInt((radius-inner)/.13f),5,18);
                    int slices=Mathf.Max(1,Mathf.CeilToInt(64f/steps));
                    for(int j=0;ramp!=null && j<slices;j++)
                    {
                        float v0=j/(float)slices,v1=(j+1)/(float)slices;
                        var dir0=Vector3.Lerp(a,b,v0);var dir1=Vector3.Lerp(a,b,v1);
                        var at0=Vector3.Lerp(q,p,v0);var at1=Vector3.Lerp(q,p,v1);
                        for(int k=0;k<rings;k++)
                        {
                            float r0=Mathf.Lerp(inner,radius,k/(float)rings);
                            float r1=Mathf.Lerp(inner,radius,(k+1)/(float)rings);
                            var aa=at0+dir0*r0;var bb=at0+dir0*r1;
                            var cc=at1+dir1*r1;var dd=at1+dir1*r0;
                            ramp.Quad(aa,bb,cc,dd,(aa+bb+cc+dd)*.25f-Up,Wood);
                        }
                    }
                    if(inner>.11f) Bar(p-Up*.055f+(a+b).normalized*.08f,p-Up*.055f+(a+b).normalized*(inner+.05f),.066f,.06f,Dark);
                    if(f.detail)
                    {
                        var l=q+a*(radius-.04f); var r=p+b*(radius-.04f);
                        if(f.Dressed) { StyledRail(l,r,1,true,i==steps-1,i==0);continue; }
                        Baluster(l,l+Up*.96f);
                        Tube(l+Up*.96f,r+Up*.96f,.035f,Brass);
                        if(i==steps-1) Baluster(r,r+Up*.96f);
                    }
                }
                return;
            }
            float run=(finish-start).magnitude;
            void Rail(Vector3 a,Vector3 b,int posts)
            {
                if(f.Dressed) { StyledRail(a,b,posts);return; }
                for(int k=0;k<=posts;k++)
                {
                    var foot=Vector3.Lerp(a,b,(float)k/posts);
                    Baluster(foot,foot+Up*.92f);
                }
                Tube(a+Up*.92f,b+Up*.92f,.036f,Brass);
            }
            void Flight(Vector3 a,Vector3 d,int n,float rise)
            {
                var side=Vector3.Cross(Up,d);
                float going=run/n, step=rise/n;
                for(int i=0;i<n;i++)
                {
                    var top=a+d*((i+.5f)*going)+Up*((i+1)*step);
                    float lip=Mathf.Min(.046f,step*.38f);
                    Box(top-Up*lip*.5f,side*(w+.016f),Up*lip,d*going,Tread);
                    if(!f.Dressed || f.craft!=Craft.Kyoto)
                        Box(top-Up*(lip+step*.5f),side*w,Up*step,d*going,f.Dressed?FrameMat:Trim);
                    if(f.Dressed && Rich) DetailTread(top,side,d,w,step,going,lip);
                }
                var b=a+d*run+Up*rise;
                var edge=side*w*.5f;
                ramp?.Slab(a-edge,a+edge,b+edge,b-edge,.125f,Wood);
                foreach(int sign in new[]{-1,1})
                {
                    var off=side*(w*.5f-.05f)*sign;
                    Bar(a+off-Up*.105f,b+off-Up*.105f,.078f,.18f,Dark);
                    if(f.detail) Rail(a+off,b+off,Mathf.Max(2,n/2));
                }
            }
            if(f.style==0) { Flight(start,forward,steps,h); return; }
            int lower=steps/2;
            float up=h*lower/steps;
            Flight(start,forward,lower,up);
            var landing=finish+Up*up;
            float gap=f.style==2?w+.12f:0;
            var center=landing+right*(gap*.5f)+forward*w*.5f-Up*.075f;
            Box(center,right*(w+gap),Up*.15f,forward*w,Tread);
            ramp?.Box(center,right*(w+gap),Up*.15f,forward*w,Wood);
            if(f.detail)
            {
                var outer=landing-right*(w/2-.045f);
                Rail(outer,outer+forward*(w-.04f),2);
                Rail(outer+forward*(w-.04f),outer+forward*(w-.04f)+right*(w+gap-.09f),3);
                if(f.style==2) Rail(landing+right*(gap+w/2-.045f),landing+right*(gap+w/2-.045f)+forward*(w-.04f),2);
            }
            if(f.style==1) Flight(landing+(forward+right)*w*.5f,right,steps-lower,h-up);
            else Flight(landing+right*gap,-forward,steps-lower,h-up);
        }

        void Roof(Vector3 mid,float x,float z,bool turn)
        {
            float h=f.height*.001f;
            var l=turn?Vector3.forward*z:Vector3.right*x;
            var d=turn?Vector3.right*x:Vector3.forward*z;
            var a=mid-l-d;var b=mid+l-d;var c=mid+l+d;var g=mid-l+d;
            float edge=f.style==0?h:.09f;
            Box(mid+Up*(edge*.5f),l*2,Up*edge,d*2,Dark);
            var lift=Up*edge;
            a+=lift;b+=lift;c+=lift;g+=lift;mid+=lift;
            Fascia(a,b);Fascia(b,c);Fascia(c,g);Fascia(g,a);
            if(f.style==0)
            {
                if(f.detail)
                {
                    void Rim(Vector3 u,Vector3 v)=>Bar(u+Up*.1f,v+Up*.1f,.09f,.2f,Trim);
                    Rim(a,b);Rim(b,c);Rim(c,g);Rim(g,a);
                }
                return;
            }
            var center=mid+Up*(h*.22f);
            if(f.style==1)
            {
                var peak=Up*h;
                Quad(a,b,c+peak,g+peak,center,Tile);
                Seams(a,b,g+peak,c+peak);
                Tri(b,c,c+peak,center,Trim); Tri(a,g,g+peak,center,Trim);
                Quad(c,g,g+peak,c+peak,center,Trim);
                if(f.detail) Bar(c+peak,g+peak,.09f,.078f,Dark);
                return;
            }
            // A full ridge yields a gable. Shorten it for a hip, collapse to a
            // vertex for a pavilion. No degenerate triangles at the apex.
            float ridge=f.style==2?1:f.style==3?Mathf.Clamp(1-d.magnitude/l.magnitude,.18f,.8f):0;
            var p=mid-l*ridge+Up*h;var q=mid+l*ridge+Up*h;
            Quad(a,b,q,p,center,Tile); Quad(c,g,p,q,center,Tile);
            Tri(a,g,p,center,f.style==2?Trim:Tile);
            Tri(b,c,q,center,f.style==2?Trim:Tile);
            Seams(a,b,p,q);Seams(c,g,q,p);
            if(f.style!=2) {Seams(a,g,p,p);Seams(b,c,q,q);}
            else if(Rich)
            {
                Bar((a+g)*.5f,p,.092f,.09f,Wood);
                Bar((b+c)*.5f,q,.092f,.09f,Wood);
            }
            if(f.detail)
            {
                if(ridge>0) Bar(p,q,.115f,.092f,Dark);
                foreach(var v in new[]{a,g}) Bar(v,p,.064f,.062f,Dark);
                foreach(var v in new[]{b,c}) Bar(v,q,.064f,.062f,Dark);
            }
        }
    }
}
