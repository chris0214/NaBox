using UnityEngine;

namespace NaRoom
{
    internal sealed partial class FixtureMesh
    {
        // Parts are modelled in metres. Smooth only the swept metal, never
        // blend the face of an escutcheon into its bevel or the timber below.
        void SoftQuad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,
            Vector3 na,Vector3 nb,Vector3 nc,Vector3 nd,int mat)
        {
            var mid=(a+b+c+d-na-nb-nc-nd)*.25f;
            int first=points.Count;
            Quad(a,b,c,d,mid,mat);
            if(polished==null)polished=new System.Collections.Generic.List<(int,Vector3)>();
            for(int j=first;j<points.Count;j++)
            {
                var q=points[j];
                polished.Add((j,(q==a?na:q==b?nb:q==c?nc:nd).normalized));
            }
        }

        // Small turned pieces. The concealed mounting face stays open.
        void Turned(Vector3 pin,Vector3 axis,float r,float h,int mat,int n=10,float bevel=.0015f,bool back=false,bool cap=true)
        {
            var x=Vector3.Cross(axis,Mathf.Abs(axis.y)>.9f?Vector3.forward:Up).normalized;
            var y=Vector3.Cross(axis,x);
            Grain(x,pin);
            bevel=Mathf.Min(bevel,Mathf.Min(r*.36f,h*.45f));
            Vector3 R(int j)
            {
                float angle=(j%n)*2*Mathf.PI/n;
                return x*Mathf.Cos(angle)+y*Mathf.Sin(angle);
            }
            var head=pin+axis*h;
            var mid=pin+axis*h*.5f;
            Vector3 Top(int j)=>head+R(j)*(r-bevel);
            for(int j=0;j<n;j++)
            {
                var u=R(j);var v=R(j+1);
                var a=pin+u*r;var b=pin+v*r;
                var c=b+axis*(h-bevel);var d=a+axis*(h-bevel);
                SoftQuad(a,b,c,d,u,v,v,u,mat);
                if(bevel>0)SoftQuad(d,c,Top(j+1),Top(j),u+axis,v+axis,v+axis,u+axis,mat);
                if(j>0 && j<n-1)
                {
                    if(cap)Tri(Top(0),Top(j),Top(j+1),mid,mat);
                    if(back)Tri(pin+R(0)*r,a,b,mid,mat);
                }
            }
        }

        // A bent lever with a short spindle, a rolled shoulder and a tapered
        // grip. Each station describes a local cross section in the bend plane.
        void Lever(Vector3 o,Vector3 outwards,Vector3 along,float size,int mat,bool small)
        {
            var across=Vector3.Cross(outwards,along);
            int count=small?5:6;
            Vector3 last=default,previous=default;
            float old=0;
            Grain(along,o);
            void Bend(float x,float z,float tilt,float radius,bool end=false)
            {
                var center=o+(outwards*z+along*x)*size;
                var dir=along*Mathf.Cos(tilt*Mathf.Deg2Rad)-outwards*Mathf.Sin(tilt*Mathf.Deg2Rad);
                float r=radius*size;
                Vector3 Ring(Vector3 n,int i)
                {
                    float a=(i%count)*2*Mathf.PI/count;
                    return n*Mathf.Cos(a)+across*Mathf.Sin(a);
                }
                if(old>0)for(int i=0;i<count;i++)
                {
                    var u=Ring(previous,i);var v=Ring(previous,i+1);
                    var a=Ring(dir,i);var b=Ring(dir,i+1);
                    SoftQuad(last+u*old,last+v*old,center+b*r,center+a*r,u,v,b,a,mat);
                    if(end && i>0 && i<count-1)Tri(center+dir*r,center+a*r,center+b*r,last,mat);
                }
                old=r;previous=dir;last=center;
            }
            Bend(0,.007f,0,.011f);
            Bend(0,.037f,0,.010f);
            Bend(.006f,.048f,45,.0098f);
            Bend(.018f,.053f,90,.0096f);
            Bend(.115f,.052f,97,.0092f);
            Bend(.119f,.051f,102,.0065f,true);
        }

        void LeverSet(Panel leaf,float w,float h,float skin,float height,bool classic)
        {
            float scale=Mathf.Min(1,w/.43f,h/.85f);
            float u=w*.5f-(classic ? .055f : .069f)*scale;
            float lockY=height-.069f*scale;
            foreach(int side in Signs)
            {
                var n=leaf.z*side;
                var seat=leaf.At(u,height,side*skin);
                Turned(seat-n*.001f*scale,n,.0275f*scale,.004f*scale,Black,14,0,cap:false);
                Turned(seat+n*.003f*scale,n,.0275f*scale,.007f*scale,Brass,14,.002f);
                Turned(seat+n*.009f*scale,n,.014f*scale,.008f*scale,classic?Brass:Black,8,0);
                Lever(seat+n*.007f*scale,n,-leaf.x,scale,Brass,false);
                var key=leaf.At(u,lockY,side*skin);
                Turned(key-n*.0006f,n,.018f*scale,.005f*scale,Brass,12);
                var hole=key+n*(.005f*scale-.0007f)+Up*.003f*scale;
                Turned(hole,n,.0046f*scale,.0009f,Black,8,0);
                var t=hole-Up*.0065f*scale+n*.00053f;
                var dx=leaf.x*.0022f*scale;
                Quad(t-dx-Up*.005f*scale,t+dx-Up*.005f*scale,t+dx+Up*.004f*scale,t-dx+Up*.004f*scale,key,Black);
            }
            if(!f.DoorClosed)
            {
                var edge=leaf.At(w*.5f+.0004f,height);
                Box(edge,leaf.x*.002f,Up*.112f*scale,leaf.z*.022f,Brass);
                Box(edge+leaf.x*.003f,leaf.x*.006f,Up*.022f*scale,leaf.z*.012f,Black);
                foreach(int s in Signs)Turned(edge+Up*(s*.045f*scale),leaf.x,.0026f*scale,.0012f,Black,6,0);
            }
        }

        // Solid bail on a round backplate. A torus replaces the old pair of
        // flat annuli. Tube radius stays constant when the opening is resized.
        void BrassRing(Panel p,float u,float y,float size)
        {
            float k=Mathf.Min(1f,size/.072f);
            foreach(int side in Signs)
            {
                var n=p.z*side;
                var hub=p.At(u,y,.018f*side);
                Turned(hub,n,.056f*k,.009f,Nut,16,.002f);
                Turned(hub+n*.008f,n,.052f*k,.006f,Gold,16,.002f);
                Turned(hub+n*.013f,n,.033f*k,.004f,Gold,12,.0016f);
                Turned(hub+n*.016f,n,.013f*k,.019f,Gold,10,.003f);
                foreach(int s in Signs)Turned(hub+n*.013f+p.x*(s*.043f*k),n,.0036f*k,.0025f,Black,6,0);
                var pivot=hub+n*.032f;
                const int links=18,sides=5;
                Vector3 Point(int i,int j,out Vector3 normal)
                {
                    float t=(i%links)*2*Mathf.PI/links;
                    float a=(j%sides)*2*Mathf.PI/sides;
                    var radial=p.x*Mathf.Sin(t)+Up*Mathf.Cos(t);
                    normal=radial*Mathf.Cos(a)+n*Mathf.Sin(a);
                    return pivot+((radial-Up)*.042f+normal*.0058f)*k;
                }
                for(int i=0;i<links;i++)for(int j=0;j<sides;j++)
                {
                    var a=Point(i,j,out var na);var b=Point(i,j+1,out var nb);
                    var c=Point(i+1,j+1,out var nc);var d=Point(i+1,j,out var nd);
                    SoftQuad(a,b,c,d,na,nb,nc,nd,Gold);
                }
            }
        }

        void Latch(Panel frame,float y,int side)
        {
            var n=side*frame.z;
            var seat=frame.At(0,y,.052f*side);
            frame.Block(0,y,.031f,.099f,.012f,Black,.056f*side);
            frame.Block(0,y,.024f,.091f,.008f,Brass,.061f*side);
            foreach(int s in Signs) Turned(seat+Up*(s*.036f)+n*.0126f,n,.0029f,.0011f,Black,6,0);
            Turned(seat+n*.012f,n,.011f,.0085f,Black,8,0);
            Lever(seat+n*.015f,n,-Up,.70f,Brass,true);
        }
    }
}
