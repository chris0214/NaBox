using UnityEngine;

namespace NaRoom
{
    internal sealed partial class FixtureMesh
    {
        // Four continuous right-angle returns around an uncluttered centre.
        void Fret(Panel p,float w,float h,float cy,float b,int mat)
        {
            float r=Mathf.Min(w,h)*.296f;
            float a=w*.5f-b*.5f,v=h*.5f-b*.5f;
            float t=Mathf.Min(w,h)*.17f;
            foreach(int i in Signs) foreach(int j in Signs)
            {
                void L(float x,float y,float u,float z)=>p.Line(i*x,cy+j*y,i*u,cy+j*z,b,.055f,mat);
                L(a,v-t,a-t*1.7f,v-t); L(a-t*1.7f,v-t,a-t*1.7f,v);
                L(a-t,v,a-t,v-t*1.7f); L(a-t,v-t*1.7f,a,v-t*1.7f);
                float corner=r*.707107f;
                L(a-t,v-t,corner,corner);
            }
            p.Arc(0,cy,r,r,b*1.39f,.059f,mat);
            p.Arc(0,cy,r,r,b*.29f,.0598f,Gold,inlay:true);
            foreach(int s in Signs)
            {
                p.Block(0,cy+s*(v+r)/2,b*.54f,v-r,.043f,mat);
                p.Block(s*(a+r)*.5f,cy,a-r,b*.54f,.043f,mat);
                foreach(int j in Signs)
                {
                    p.Line(j*(a-t),cy+s*(v-t),j*a,cy+s*v,b*.56f,.04f,mat);
                    // A small pressed lozenge instead of a solid square block.
                    var centre=p.At(j*(a-t*.51f),cy+s*(v-t*.48f));
                    float size=t*.255f;
                    var x=p.x*size;var y=Up*size;var z=p.z*.029f;
                    for(int k=0;k<4;k++)
                    {
                        var b0=centre+x;var b1=centre+y;
                        Quad(b0-z,b1-z,b1+z,b0+z,centre,Gold);
                        Tri(b0-z,b1-z,centre-p.z*.038f,centre,Gold);
                        Tri(b0+z,b1+z,centre+p.z*.038f,centre,Gold);
                        (x,y)=(y,-x);
                    }
                    p.Rim(j*(a-t*.51f),cy+s*(v-t*.48f),t,t,b*.37f,.048f,mat);
                }
            }
        }

        void StoneArch(Panel p,float w,float h,float depth,bool physical)
        {
            float sx=w/1.04f,sy=h/1.36f,sz=depth/.172f;
            if(!physical) Insert(Vault,p.origin-p.z*(.0475f*sz),p.x*sx,Up*sy,p.z*sz);
            // Fill the four corners of the rectangular wall cut. The inner
            // opening shares the spring line and radii of the salvaged stonework.
            float rx=.302f*sx,ry=.302f*sy,y=.84f*sy,lo=.144f*sy;
            float thick=depth*.82f,b=Mathf.Min(w,h)*.019f;
            p.Block(0,lo/2,w,lo,thick,Stone);
            foreach(int s in Signs) p.Block(s*(w*.5f+rx)*.5f,(lo+h)/2,w*.5f-rx,h-lo,thick,Stone);
            for(int j=0;j<24;j++)
            {
                float a=Mathf.PI*j/24,c=Mathf.PI*(j+1)/24;
                Vector3 At(float v,int face,bool high)=>p.At(rx*Mathf.Cos(v),high?h:y+ry*Mathf.Sin(v),face*thick*.5f);
                Prism(At(a,1,true),At(c,1,true),At(c,-1,true),At(a,-1,true),
                    At(a,1,false),At(c,1,false),At(c,-1,false),At(a,-1,false),Stone);
            }
            if(f.detail) p.Block(0,(lo+y+ry)/2,rx*2,y+ry-lo,.009f,Glass);
            if(physical) return;
            p.Arc(0,y,rx,ry,b*1.6f,.081f,Nut,0,180);
            p.Block(0,y,2*rx,b*1.7f,.079f,Nut);
            for(int i=1;i<8;i++)
                p.Line(0,y,rx*Mathf.Cos(Mathf.PI*i/8),y+ry*Mathf.Sin(Mathf.PI*i/8),b*.6f,.044f,Gold);
            p.Disc(0,y,b*2,.085f,Gold);
            Grid(p,2*rx,y-lo,lo,b*.87f,Nut,Mathf.Max(2,f.count),Mathf.Max(2,f.rows));
        }

        static void Grid(Panel p,float w,float h,float lo,float b,int mat,int cols,int rows)
        {
            for(int k=1;k<cols;k++) p.Block(w*((float)k/cols-.5f),lo+h/2,b,h,.052f,mat);
            for(int k=1;k<rows;k++) p.Block(0,lo+h*k/rows,w,b,.049f,mat);
        }

        void WindowLights(Panel p,float w,float h,float lo,bool rich)
        {
            float b=Mathf.Min(.033f,w/f.count*.18f,h/f.rows*.18f);
            float cy=lo+h*.5f;
            bool rose=rich && f.craft==Craft.Gothic;
            if(f.detail && !rose) p.Block(0,cy,w,h,.009f,Glass);
            if(!rich) { Grid(p,w,h,lo,b,FrameMat,f.count,f.rows);return; }
            float m=Mathf.Min(w,h);
            p.Rim(0,cy,w,h,b*.62f,.068f,FrameMat);
            switch(f.craft)
            {
                case Craft.Jiangnan:
                    Fret(p,w,h,cy,b*.76f,Red);
                    // Each additional division is a border stile rather than a bar across the moon.
                    for(int i=1;i<f.count;i++) foreach(int s in Signs)
                        p.Block(s*(.5f-.18f*i/f.count)*w,cy,b*.4f,h,.048f,Nut);
                    for(int j=1;j<f.rows;j++) foreach(int s in Signs)
                        p.Block(0,cy+s*(.5f-.18f*j/f.rows)*h,w,b*.4f,.048f,Nut);
                    break;
                case Craft.Kyoto:
                    Grid(p,w,h,lo,b,Nut,f.count,f.rows);
                    int n=Mathf.Clamp(Mathf.RoundToInt(w/.129f/f.count),2,9)*f.count;
                    for(int i=1;i<n;i++) if(i%(n/f.count)!=0)
                        p.Block(w*((float)i/n-.5f),cy,b*.48f,h,.034f,Cedar);
                    foreach(int s in Signs)
                    {
                        p.Block(0,cy+h*.325f*s,w,b*.63f,.039f,Cedar);
                        p.Block(0,cy+h*.365f*s,w,b*.35f,.037f,Nut);
                    }
                    // Kumiko diamonds in the transom. Keep the main glazing clear.
                    int repeats=Mathf.Clamp(Mathf.RoundToInt(w/(h*.16f)),2,14);
                    float dx=w/repeats;
                    for(int i=0;i<repeats;i++)
                    {
                        float u=-w*.5f+(i+.5f)*dx,v=cy+h*.431f;
                        foreach(int s in Signs) foreach(int j in Signs)
                            p.Line(u+j*dx*.5f,v,u,v+s*h*.066f,b*.354f,.038f,Cedar);
                    }
                    break;
                case Craft.Classical:
                    Grid(p,w,h,lo,b,Nut,f.count,f.rows);
                    for(int i=0;i<f.count;i++) p.Rim(w*((i+.5f)/f.count-.5f),cy,w/f.count-b*.8f,h,b*.42f,.053f,Gold);
                    p.Block(0,lo+h*.754f,w,b,.054f,Nut);
                    break;
                case Craft.Gothic:
                    RoseLight(p,w,h,lo,b);
                    break;
                case Craft.Deco:
                    Grid(p,w,h,lo,b*.74f,Jade,f.count,f.rows);
                    float y=lo+h*.36f;
                    foreach(int s in Signs)
                        for(int i=0;i<5;i++)
                        {
                            float u=(.45f-.076f*i)*w*s;
                            p.Line(0,y,u,lo+h*(.60f+.074f*i),b*.45f,.037f,Gold);
                            p.Block(u,y-h*.18f,b*.42f,h*.36f,.039f,Gold);
                            p.Block(u,lo+h*(.80f+.037f*i),b*.44f,h*(.40f-.074f*i),.039f,Gold);
                        }
                    p.Arc(0,y,m*.196f,m*.196f,b*.71f,.061f,Jade,0,180);
                    p.Disc(0,y,m*.076f,.065f,Gold);
                    p.Block(0,y,w,b*.83f,.069f,Jade);
                    break;
            }
        }

        void RoseLight(Panel p,float w,float h,float lo,float b)
        {
            float r=Mathf.Min(w*.258f,h*.219f),y=lo+h-1.12f*r;
            float rail=y-r*1.13f;
            int lights=Mathf.Max(2,f.count);
            float span=w/lights,rise=Mathf.Min(span*.81f,(rail-lo)*.68f);
            float shoulder=rail-rise;
            Grid(p,w,rail-lo,lo,b,Dark,lights,f.rows);
            if(f.detail) p.Block(0,lo+h*.5f,w,h,.008f,Glass);
            for(int i=0;i<lights;i++)
            {
                float u=span*(.5f+i)-w*.5f;
                p.Lancet(u,shoulder,span*.49f,rise,b,.061f,Dark);
                p.Lancet(u,shoulder,span*.40f,rise*.82f,b*.44f,.042f,Gold);
                float height=shoulder-lo;
                int cells=Mathf.Clamp(Mathf.RoundToInt(height/span*2),1,6);
                for(int k=0;k<cells;k++)
                {
                    float baseY=lo+height*k/cells,half=height*.5f/cells;
                    foreach(int s in Signs)
                    {
                        p.Line(u,baseY,u+s*span*.44f,baseY+half,b*.43f,.035f,Dark);
                        p.Line(u,baseY+2*half,u+s*span*.44f,baseY+half,b*.43f,.035f,Dark);
                    }
                    if(f.detail)
                    {
                        float dy=half*.965f,dx=span*.42f;
                        var mid=p.At(u,baseY+half);
                        foreach(int s in Signs) foreach(int j in Signs) foreach(int face in Signs)
                        {
                            float t=face*.006f;
                            Tri(p.At(u,baseY+half,t),p.At(u+dx*s,baseY+half,t),p.At(u,baseY+half+dy*j,t),
                                mid,s==j?Green:Blue);
                        }
                        p.Disc(u,baseY+half,Mathf.Min(span,half)*.29f,.041f,(i+k)%2==0?Ruby:Amber,0,8);
                    }
                }
            }
            p.Block(0,rail,w,b*.76f,.054f,Dark);
            foreach(int s in Signs)
            {
                float u=s*(w*.25f+r*.5f),half=(w*.5f-r)*.5f;
                p.Line(u-half,rail,u+half,lo+h,b*.59f,.053f,Dark);
                p.Line(u+half,rail,u-half,lo+h,b*.59f,.053f,Dark);
            }
            p.Arc(0,y,r,r,b*1.47f,.064f,Dark);
            p.Arc(0,y,.89f*r,.89f*r,b*.45f,.051f,Gold);
            for(int i=0;i<10;i++)
            {
                float a=2*Mathf.PI*i/10,u=r*.63f*Mathf.Cos(a),v=y+r*.63f*Mathf.Sin(a);
                if(f.detail) p.Disc(u,v,r*.19f,.022f,i%2==0?Blue:Ruby,0,12);
                p.Arc(u,v,r*.19f,r*.19f,Mathf.Min(b*.44f,r*.05f),.042f,Dark);
                p.Line(0,y,u*.73f,y+(v-y)*.73f,b*.46f,.042f,Gold);
            }
            if(f.detail)
            {
                p.Disc(0,y,.284f*r,.053f,Amber);
                p.Rosette(0,y,.238f*r,10,Gold,Ruby,.058f);
            }
            p.Arc(0,y,.291f*r,.291f*r,b*.56f,.055f,Dark);
        }
    }
}
