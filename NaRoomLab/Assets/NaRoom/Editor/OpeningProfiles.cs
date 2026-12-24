using UnityEngine;

namespace NaRoom
{
    internal sealed partial class FixtureMesh
    {
        // Cross section measured from the clear opening. Matching rings share
        // 45-degree mitres. Only the visible skin is drawn (no stacked boxes).
        void Moulding(Panel p,float w,float h,float b,float depth,bool door,int body,int shadow)
        {
            float clear=door?w*.5f-.003f:w*.5f-b;
            float ceiling=door?h-.003f:h-b;
            float face=depth*.5f;
            float lastR=0,lastZ=0;
            void Band(float r,float z,int material)
            {
                float dr=r-lastR,dz=z-lastZ;
                foreach(int s in Signs)
                {
                    Vector3 Point(int i,float u,float t)
                    {
                        i%=4;
                        float y=i==1 || i==2 ? ceiling+u : door?0:b-u/1.32f;
                        return p.At((i<2?-1:1)*(clear+u),y,s*t);
                    }
                    // Run one continuous reveal through the full wall thickness.
                    bool reveal=lastR==0 && r==0;
                    if(reveal && s<0)continue;
                    for(int k=0;k<(door?3:4);k++)
                    {
                        float from=reveal?-z:lastZ;
                        var a=Point(k,lastR,from);var c=Point(k+1,lastR,from);
                        var d=Point(k+1,r,z);var e=Point(k,r,z);
                        var radial=k==0?-p.x:k==1?Up:k==2?p.x:-Up;
                        var outward=p.z*(s*dr)-radial*dz;
                        Grain(k%2==0?Up:p.x,p.origin,k);
                        Quad(a,c,d,e,(a+c+d+e)*.25f-outward,material);
                    }
                }
                lastR=r;lastZ=z;
            }
            float lip=Mathf.Min(.005f,b*.11f);
            float outer=door?b+.003f:b*1.32f;
            Band(0,face-.009f,body);
            Band(lip,face-.004f,body);
            Band(outer*.20f,face-.007f,body);
            Band(outer*.27f,face-.007f,shadow);
            Band(outer*.38f,face+.005f,body);
            Band(outer-lip,face+.005f,body);
            Band(outer,face,body);
            Band(outer,face-.022f,body);
            if(!door)return;
            // Door plinth projects just beyond the baseboard and dies into the
            // upright. Keep the full walkable aperture free of a raised sill.
            float baseH=Mathf.Min(h*.29f,Mathf.Clamp(2.15f*b,.12f,.19f));
            float foot=Footprint(b);
            foreach(int side in Signs)
            foreach(int s in Signs)
            {
                var across=p.x*side;
                var front=p.z*s;
                Vector3 At(float x,float y,float t)=>p.At(side*(w*.5f+x),y,t*s);
                Grain(Up,p.origin,side);
                float prevY=0,prevX=foot,prevT=face+.014f;
                void Course(float y,float reach,float t,int mat)
                {
                    float chamfer=Mathf.Min(.004f,b*.1f);
                    Vector3 Point(int i,float yy,float xx,float tt)=>At(
                        i==0?0:i==1?chamfer:i==2?xx-chamfer:xx,yy,
                        i==4?face-.022f:i==0 || i==3?tt-chamfer:tt);
                    for(int k=0;k<4;k++)
                    {
                        var a=Point(k,prevY,prevX,prevT);var c=Point(k+1,prevY,prevX,prevT);
                        var d=Point(k+1,y,reach,t);var e=Point(k,y,reach,t);
                        var normal=k==0?front-across:k==1?front:k==2?front+across:across;
                        Quad(a,c,d,e,(a+c+d+e)*.25f-normal,mat);
                    }
                    prevT=t;prevY=y;prevX=reach;
                }
                Course(baseH-.012f,foot,face+.014f,body);
                Course(baseH-.008f,foot-.002f,face+.010f,body);
                Course(baseH-.005f,foot-.003f,face+.009f,shadow);
                Course(baseH,b,face+.004f,body);
            }
        }

        void HingePins(Panel p,int side,float w,float h,float depth,int mat)
        {
            if(h<.55f || w<.32f)return;
            float x=side*(w*.5f+.001f),z=depth*.5f+.009f;
            foreach(float y in new[]{h*.165f,h*.835f})
            {
                var center=p.At(x,y,z);
                p.Block(x+side*.018f,y,.034f,.089f,.005f,mat,z-.003f);
                Turned(center-Up*.048f,Up,.0076f,.096f,mat,8,.0014f,true);
                foreach(int s in Signs)
                    Turned(center+Up*(s*.024f),Up*s,.0079f,.0028f,Black,8,0,cap:false);
            }
        }

        static float Footprint(float b)=>b+Mathf.Min(b*.13f,.009f);

        // Chamfered stone or wood stool. A small recess under the bead reads
        // even with flat lighting. Ends close independently of the wall depth.
        void Stool(Panel p,float half,float depth,int mat)
        {
            float z=depth*.5f+.054f;
            var edge=new[]{new Vector2(-z+.005f,0),new Vector2(z-.005f,0),
                new Vector2(z,-.005f),new Vector2(z,-.029f),new Vector2(z-.004f,-.034f),
                new Vector2(z-.017f,-.034f),new Vector2(z-.026f,-.046f),
                new Vector2(-z+.026f,-.046f),new Vector2(-z+.017f,-.034f),
                new Vector2(-z+.004f,-.034f),new Vector2(-z,-.029f),new Vector2(-z,-.005f)};
            Grain(p.x,p.origin,2);
            var inside=p.At(0,-.019f);
            Vector3 At(int i,int sign)=>p.At(sign*half,edge[i].y,edge[i].x);
            for(int i=0;i<edge.Length;i++)
            {
                int next=(i+1)%edge.Length;
                Quad(At(i,-1),At(next,-1),At(next,1),At(i,1),inside,mat);
                foreach(int s in Signs)Tri(p.At(s*half,-.019f),At(i,s),At(next,s),inside,mat);
            }
        }

        // Trim reaches the side of the fitted plinth, never the centreline of
        // the casing. Use the same dimensions as the rendered frame above.
        static float TrimStop(Layout plan,Wall wall,int at,bool start,int height,out bool housed)
        {
            housed=false;
            foreach(var frame in plan.fixtures)
            {
                if(!frame.Frame)continue;
                var d=plan.openings.Find(o=>o.id==frame.anchor);
                if(d.id!=0){if(d.wall!=wall.id)continue;}
                else if(!plan.cuts.Exists(c=>c.id==frame.anchor && c.wall && c.host==wall.id))continue;
                var a=plan.PortalAt(frame.anchor);
                if(a.bottom>=height || (start?a.right:a.left)!=at)continue;
                float b=Mathf.Min(frame.width*.001f,Mathf.Min(a.right-a.left,a.top-a.bottom)*.00018f);
                if(frame.kind==FixtureKind.Door)
                {
                    // The straight lower portion conceals the entire return of
                    // a standard skirting. Taller caps still need their end face.
                    float footH=Mathf.Min((a.top-a.bottom)*.00029f,Mathf.Clamp(2.15f*b,.12f,.19f));
                    housed=!frame.plain && height*.001f<=footH-.012f;
                    return frame.plain?b:Footprint(b)-.0015f;
                }
                if(!frame.plain && frame.craft==Craft.Classical && frame.style==0)return 0;
                return frame.plain?0:b*.32f-.001f;
            }
            return 0;
        }
    }
}
