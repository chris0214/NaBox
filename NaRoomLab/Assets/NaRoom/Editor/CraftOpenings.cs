using UnityEngine;

namespace NaRoom
{
    internal sealed partial class FixtureMesh
    {
        // A panel's coordinates are metres about the midpoint of its bottom edge.
        // Reuse the same plane for either wall axis, hinged leaves and parked screens.
        sealed class Panel
        {
            readonly FixtureMesh mesh;
            internal readonly Vector3 origin,x,z;
            internal Panel(FixtureMesh mesh,Vector3 origin,Vector3 x,Vector3 z)
            { this.mesh=mesh;this.origin=origin;this.x=x;this.z=z; }
            internal Vector3 At(float u,float v,float t=0)=>origin+x*u+Up*v+z*t;
            internal void Block(float u,float v,float w,float h,float d,int mat,float t=0)
                =>mesh.Box(At(u,v,t),x*w,Up*h,z*d,mat);
            internal void Line(float a,float b,float c,float d,float width,float depth,int mat,float t=0)
            {
                var along=x*(c-a)+Up*(d-b);
                if(along.sqrMagnitude<1e-9f) return;
                var side=Vector3.Cross(z,along.normalized);
                mesh.Box(At((a+c)*.5f,(b+d)*.5f,t),along,side*width,z*depth,mat);
            }
            internal void Rim(float cx,float cy,float w,float h,float bar,float depth,int mat,float t=0)
            {
                if(mesh.joinery && w>2*bar && h>2*bar)
                {
                    mesh.Mitre(this,cx,cy,w,h,bar,depth,mat,t);
                    return;
                }
                foreach(int s in Signs)
                {
                    Block(cx+s*(w-bar)*.5f,cy,bar,h,depth,mat,t);
                    Block(cx,cy+s*(h-bar)*.5f,w-2*bar,bar,depth,mat,t);
                }
            }
            // Sloping mitred sides give the raised field a highlight from either side of a door.
            internal void Field(float cy,float w,float h,float inset,int mat)
            {
                Vector3 Corner(int i,float bevel,float t)=>At((i==0 || i==3?-1:1)*(w*.5f-bevel),
                    cy+(i<2?-1:1)*(h*.5f-bevel),t);
                foreach(int s in Signs)
                {
                    var inside=At(0,cy);
                    for(int i=0;i<4;i++)
                    {
                        int j=(i+1)%4;
                        mesh.Grain(i%2==0?x:Up,At(0,cy),i);
                        mesh.Quad(Corner(i,0,s*.021f),Corner(j,0,s*.021f),Corner(j,inset,s*.041f),
                            Corner(i,inset,s*.041f),inside,mat);
                    }
                    mesh.Grain(Up,At(0,cy),5);
                    mesh.Quad(Corner(0,inset,s*.041f),Corner(1,inset,s*.041f),Corner(2,inset,s*.041f),
                        Corner(3,inset,s*.041f),inside,mat);
                }
            }
            // Faceted relief with individual leaves and a contrasting central boss.
            internal void Rosette(float u,float v,float r,int petals,int edge,int centre,float depth)
            {
                Vector3 Petal(float a,float radius,float t)=>At(u+r*radius*Mathf.Cos(a),v+r*radius*Mathf.Sin(a),t);
                int sides=Mathf.Clamp(petals*2,8,16);
                Disc(u,v,r,depth,edge,0,sides);
                Disc(u,v,r*.87f,depth+.002f,centre,0,sides);
                for(int k=0;k<petals;k++)
                {
                    float a=(float)k*2*Mathf.PI/petals,da=2.63f/petals;
                    foreach(int s in Signs)
                    {
                        float t=s*(depth*.5f+.0011f);
                        var inner=Petal(a,.14f,t);var tip=Petal(a,.93f,t);
                        var left=Petal(a-da,.59f,t);var right=Petal(a+da,.59f,t);
                        var peak=Petal(a,.56f,t+s*.16f*r);
                        var mid=At(u,v);
                        mesh.Tri(inner,left,peak,mid,edge);mesh.Tri(left,tip,peak,mid,edge);
                        mesh.Tri(tip,right,peak,mid,edge);mesh.Tri(right,inner,peak,mid,edge);
                    }
                }
                Disc(u,v,r*.216f,depth+r*.38f,edge,0,r>.065f?10:7);
            }
            internal void Disc(float u,float v,float r,float length,int mat,float t=0,int n=16)
                =>mesh.Tube(At(u,v,t-length/2),At(u,v,t+length/2),r,mat,n);
            // Continuous elliptical band with real inner/outer and reveal surfaces.
            internal void Arc(float u,float v,float rx,float ry,float bar,float depth,int mat,
                              float from=0,float to=360,float t=0,bool inlay=false)
            {
                // Bound the chord error instead of giving a keyhole the same
                // ring count as a full-height window. Close complete circles once.
                bool loop=to-from>=359.99f;
                int full=Mathf.Clamp(Mathf.CeilToInt(Mathf.Sqrt(Mathf.Max(rx,ry))*52f),12,40);
                full=(full+3)/4*4;
                int count=Mathf.Max(5,Mathf.CeilToInt((to-from)*full/360));
                Vector3 P(int i,int s,int face)
                {
                    if(loop && i==count)i=0;
                    float a=Mathf.Lerp(from,to,(float)i/count)*Mathf.Deg2Rad;
                    return At(u+(rx+s*bar*.5f)*Mathf.Cos(a),v+(ry+s*bar*.5f)*Mathf.Sin(a),t+face*depth*.5f);
                }
                for(int i=0;i<count;i++)
                {
                    var a=P(i,-1,1);var b=P(i,1,1);var c=P(i+1,1,1);var d=P(i+1,-1,1);
                    var e=P(i,-1,-1);var f=P(i,1,-1);var g=P(i+1,1,-1);var h=P(i+1,-1,-1);
                    var mid=(a+b+c+d+e+f+g+h)/8;
                    mesh.Quad(a,b,c,d,mid,mat);mesh.Quad(e,f,g,h,mid,mat);
                    if(inlay)continue;
                    mesh.Quad(a,d,h,e,mid,mat);mesh.Quad(b,c,g,f,mid,mat);
                    if(!loop && i==0) mesh.Quad(a,b,f,e,mid,mat);
                    if(!loop && i==count-1) mesh.Quad(c,d,h,g,mid,mat);
                }
            }
            internal void Lancet(float u,float v,float half,float rise,float b,float d,int mat)
            {
                // Two intersecting circle segments meeting in a pointed crown.
                foreach(int s in Signs) for(int i=0;i<9;i++)
                {
                    float p=i*Mathf.PI/27,q=(i+1)*Mathf.PI/27;
                    Line(u+s*half*(2*Mathf.Cos(p)-1),v+rise*Mathf.Sin(p)*1.1547005f,
                         u+s*half*(2*Mathf.Cos(q)-1),v+rise*Mathf.Sin(q)*1.1547005f,b,d,mat);
                }
            }
        }

        static readonly int[] Signs={-1,1};
        void StyledPortal(Portal a,bool physical)
        {
            Vector3 x=a.vertical?Vector3.forward:Vector3.right;
            Vector3 z=(a.vertical?Vector3.right:Vector3.forward)*(f.reverse?-1:1);
            var center=(a.vertical?Vector3.right:Vector3.forward)*(a.line*.001f)
                +x*((a.left+a.right)*.0005f)+Up*(a.bottom*.001f);
            var p=new Panel(this,center,x,z);
            float w=(a.right-a.left)*.001f,h=(a.top-a.bottom)*.001f;
            float b=Mathf.Min(f.width*.001f,Mathf.Min(w,h)*.18f),depth=a.thickness*.001f+.04f;
            bool door=f.kind==FixtureKind.Door,rich=Rich && !physical;
            if(!door)
            {
                bool arched=!openingFrame && !f.plain && f.craft==Craft.Classical && f.style==0;
                if(arched && wire==null)
                {
                    StoneArch(p,w,h,depth,physical);
                    return;
                }
                if(rich)Moulding(p,w,h,b,depth,false,FrameMat,Japanese?Black:Nut);
                else p.Rim(0,h/2,w,h,b,depth,FrameMat);
                if(!physical && a.bottom>60)Stool(p,w*.5f+1.4f*b,depth,FrameMat);
                if(rich) Casing(p,w,h,b,depth,false);
                if(!openingFrame)WindowLights(p,w-2*b,h-2*b,b,rich);
                return;
            }

            // Keep the rendered jamb clear of the wall reveal without changing collision.
            float lip=physical?0:Mathf.Min(.004f,b*.14f);
            if(rich)Moulding(p,w,h,b,depth,true,FrameMat,Japanese?Black:Nut);
            else
            {
                foreach(int s in Signs)p.Block(s*(w+b-lip)*.5f,(h-lip)/2,b+lip,h-lip,depth,FrameMat);
                p.Block(0,h+(b-lip)/2,w+2*b,b+lip,depth,FrameMat);
            }
            if(rich) Casing(p,w,h,b,depth,true);
            if(f.style==0 || openingFrame) return;
            float span=w/f.style;
            for(int i=0;i<f.style;i++)
            {
                int sign=i==0?-1:1;
                Panel leaf;
                if(f.DoorClosed)
                    leaf=new Panel(this,p.At(sign*(w-span)*.5f,.009f),x*(-sign),z);
                else if(f.craft==Craft.Kyoto)
                    leaf=new Panel(this,p.At(sign*(w+span)*.5f,.009f,depth*.5f+.08f),x*(-sign),z);
                else
                    {
                    leaf=new Panel(this,p.At(sign*(w*.5f+.032f),.009f,depth*.5f+.011f+span*.5f),z,x*sign);
                    if(rich)HingePins(p,sign,w,h,depth,Black);
                }
                float lw=span-.008f,lh=h-.018f;
                if(!rich || lw<.24f || lh<.46f)
                    leaf.Block(0,lh*.5f,lw,lh,.045f,Timber);
                else DoorLeaf(leaf,lw,lh);
            }
        }

        void Casing(Panel p,float w,float h,float b,float depth,bool door)
        {
            bool east=f.craft==Craft.Jiangnan,jp=f.craft==Craft.Kyoto;
            int mat=FrameMat,accent=jp?Black:f.craft==Craft.Gothic?Nut:Gold;
            float edge=door?w+2*b:w,top=door?h+b:h;
            // The jamb, inset and foot are one profiled surround below the cornice.
            p.Block(0,top+.12f*b,edge+1.3f*b,b*.32f,depth+.05f,accent);
            p.Block(0,top+.44f*b,edge+2.2f*b,b*.4f,depth+.112f,mat);
            if(east || jp)
            {
                p.Block(0,top+.78f*b,edge+3.5f*b,b*.36f,depth+.17f,Black);
                foreach(int s in Signs)
                {
                    float u=s*(edge*.5f-.2f*b);
                    p.Block(u,top-.53f*b,b*1.7f,b*.89f,depth+.09f,east?Jade:Nut);
                    p.Block(u,top-.55f*b,b*.68f,b*.5f,depth+.109f,accent);
                    if(east) p.Line(u+s*b*1.2f,top+.78f*b,u+s*3*b,top+1.5f*b,b*.37f,depth+.17f,Black);
                }
            }
            if(f.craft==Craft.Classical)
            {
                p.Block(0,top+1.02f*b,edge+1.15f*b,.8f*b,depth+.061f,Stone);
                p.Block(0,top+1.54f*b,edge+2.9f*b,.32f*b,depth+.16f,Stone);
                int n=Mathf.Clamp(Mathf.RoundToInt(edge/(b*1.3f)),4,28);
                for(int k=0;k<n;k++) p.Block(edge*((k+.5f)/n-.5f),top+1.15f*b,b*.58f,b*.49f,depth+.124f,Stone);
            }
            if(f.craft==Craft.Deco)
                for(int k=0;k<3;k++)
                {
                    p.Block(0,top+b*(.9f+k*.54f),edge*(.76f-k*.21f),b*.63f,depth+.092f,Jade);
                    p.Block(0,top+b*(1.16f+k*.54f),edge*(.76f-k*.21f),b*.10f,depth+.102f,Gold);
                }
        }

        void DoorLeaf(Panel p,float w,float h)
        {
            float unit=Mathf.Min(w,h*.5f),b=unit*.085f;
            int mat=Timber;
            if(f.craft==Craft.Kyoto)
            {
                var scale=h/1.751f;
                Insert(Shoji,p.origin-Up*(.002f*scale),p.x*(w/.87f),Up*scale,p.z);
                p.Block(0,h*.565f,w*.925f,h*.83f,.004f,Paper);
                // Shoji already has a recessed pull in each stile. A second
                // handle at the panel position would sit in the rice paper.
                return;
            }
            p.Block(0,h/2,w,h,.036f,mat);
            p.Rim(0,h/2,w,h,b,.05f,mat);
            void Raised(float y,float height,int field,int bead)
            {
                float span=w-2*b;
                p.Block(0,y,span,height,.043f,field);
                p.Rim(0,y,span,height,b*.25f,.057f,bead);
                p.Rim(0,y,span-.68f*b,height-.68f*b,b*.12f,.052f,bead);
                p.Field(y,span-1.29f*b,height-1.29f*b,b*.55f,field);
            }
            switch(f.craft)
            {
                case Craft.Jiangnan:
                    Raised(.227f*h,.36f*h,Red,Nut);
                    p.Block(0,h*.716f,w-2*b,h*.48f,.04f,Paper);
                    p.Rim(0,h*.716f,w-2*b,h*.48f,b*.38f,.063f,Nut);
                    Fret(p,w-2.45f*b,h*.48f-.45f*b,h*.716f,b*.24f,Red);
                    foreach(int s in Signs) p.Block(s*(w-b)*.5f,h/2,.075f*b,h-.1f*b,.054f,Gold);
                    BrassRing(p,w*.33f,h*.443f,b);
                    p.Rim(0,h*.227f,w-b*5.12f,h*.36f-b*3.1f,b*.082f,.087f,Gold);
                    foreach(int i in Signs) foreach(int j in Signs)
                    {
                        float u=i*(w*.5f-b*2.6f),v=h*.227f+j*(h*.18f-b*1.59f);
                        p.Rim(u-i*b*.39f,v-j*b*.39f,b*.77f,b*.77f,b*.087f,.089f,Gold);
                    }
                    p.Rosette(0,h*.227f,b*1.14f,8,Gold,Red,.09f);
                    return;
                case Craft.Classical:
                    Raised(h*.226f,h*.351f,Nut,Gold);
                    Raised(h*.716f,h*.47f,Nut,Gold);
                    p.Arc(0,h*.716f,w*.192f,h*.155f,b*.15f,.088f,Gold);
                    p.Arc(0,h*.716f,w*.219f,h*.166f,b*.097f,.088f,Gold);
                    p.Rosette(0,h*.716f,b*1.3f,12,Gold,Nut,.09f);
                    foreach(int i in Signs)
                    {
                        p.Block(0,h*.716f+i*h*.09f,b*.119f,h*.12f,.089f,Gold);
                        foreach(int j in Signs) p.Rosette(w*.261f*j,h*.716f+h*.155f*i,b*.398f,6,Gold,Nut,.09f);
                    }
                    break;
                case Craft.Gothic:
                    for(int j=0;j<6;j++) p.Block((j-2.5f)*w/6,h*.5f,w*.159f,h-.025f,.052f,Nut);
                    foreach(int s in Signs)
                    {
                        p.Block(0,h*(.5f+s*.342f),w*.97f,b*.65f,.065f,Black);
                        for(int j=0;j<5;j++) p.Disc((j-2)*w*.194f,h*(.5f+s*.342f),b*.105f,.071f,Gold,0,8);
                        p.Block(s*w*.34f,h*.54f,b*.5f,h*.31f,.065f,Dark);
                    }
                    p.Lancet(0,h*.695f,w*.34f,h*.206f,b*.49f,.068f,Dark);
                    p.Rosette(0,h*.667f,w*.145f,8,Gold,Black,.074f);
                    foreach(int s in Signs)
                    {
                        p.Line(s*w*.215f,h*.393f,s*w*.215f,h*.653f,b*.23f,.063f,Dark);
                        p.Lancet(s*w*.15f,h*.393f,w*.15f,h*.126f,b*.27f,.061f,Dark);
                        p.Disc(s*w*.34f,h*.393f,b*.45f,.069f,Dark,0,8);
                    }
                    break;
                case Craft.Deco:
                    p.Rim(0,h/2,w-2*b,h-2*b,b*.18f,.056f,Gold);
                    for(int k=-3;k<=3;k++)
                    {
                        float u=w*k*.096f,v=h*(.79f-Mathf.Abs(k)*.066f);
                        p.Block(u,(v+2*b)/2,b*.19f,v-2*b,.059f,Gold);
                        p.Line(u,v,0,h*.827f,b*.14f,.061f,Gold);
                    }
                    p.Disc(0,h*.814f,w*.109f,.063f,Gold);
                    p.Disc(0,h*.814f,w*.079f,.069f,Patina);
                    p.Arc(0,h*.814f,w*.173f,w*.173f,b*.14f,.061f,Gold,0,180);
                    for(int j=0;j<9;j++)
                    {
                        float a=Mathf.PI*j/8;
                        p.Line(w*.108f*Mathf.Cos(a),h*.814f+w*.108f*Mathf.Sin(a),
                            w*.256f*Mathf.Cos(a),h*.814f+w*.256f*Mathf.Sin(a),b*.126f,.056f,Gold);
                    }
                    break;
            }
            if(f.craft==Craft.Classical)
            {
                LeverSet(p,w,h,.025f,.443f*h,true);
                return;
            }
            p.Block(w*.365f,h*.445f,b*.66f,b*3.7f,.065f,Gold);
            foreach(int s in Signs)
            {
                foreach(int j in Signs) p.Disc(w*.365f,h*.445f+j*b,b*.14f,.045f,Gold,s*.05f);
                p.Block(w*.365f,h*.445f,b*.24f,b*2.33f,.019f,Black,s*.072f);
            }
        }
    }
}
