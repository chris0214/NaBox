using UnityEngine;

namespace NaRoom
{
    internal sealed partial class FixtureMesh
    {
        void StyledColumn(bool physical)
        {
            float h=f.height*.001f,w=f.width*.001f;
            var x=Vector3.right;var z=Vector3.forward;
            bool classic=f.craft==Craft.Classical,goth=f.craft==Craft.Gothic;
            bool east=f.craft==Craft.Jiangnan,jp=f.craft==Craft.Kyoto;
            bool turned=classic && f.style!=2;
            bool fine=Rich && !physical && f.detail;
            float unit=Mathf.Min(w,h*.32f),baseH=f.detail?unit*.62f:0;
            int faces=f.style==0?4:f.style==1?24:8;
            if(turned) faces=24;
            int shaft=classic || goth?Stone:Timber;
            void Band(float bottom,float height,float scale,int mat,int sides=0)
            {
                if(sides==0) sides=faces;
                var foot=start+Up*bottom;
                if(sides==4) Box(foot+Up*height*.5f,x*(scale*w),Up*height,z*(scale*w),mat);
                else Tube(foot,foot+Up*height,w*.5f*scale,mat,sides);
            }
            if(turned && fine)
            {
                bool ionic=f.style==1;
                float scale=w/.47f;
                Insert(ionic?Ionic:Corinthian,start,x*scale,Up*Mathf.Min(scale,h/1.22f),z*scale,h,ionic?3.099f:3.359f);
                return;
            }
            Band(baseH,h-baseH*2,1,shaft);
            if(!f.detail) return;
            int foot=jp?Black:classic || east || goth?Stone:Jade;
            if(!fine)
            {
                Band(0,baseH,1.22f,foot,4);
                Band(h-baseH,baseH,1.22f,shaft);
                return;
            }
            // Plinth, shoe and two thin astragals at the shaft.
            Band(0,baseH*.32f,1.38f,foot,4);
            Band(baseH*.32f,baseH*.16f,1.28f,foot);
            Band(baseH*.48f,baseH*.4f,1.14f,foot);
            Band(baseH*.88f,baseH*.12f,1.24f,east || jp?Black:foot);
            Band(baseH,unit*.053f,1.09f,goth?Stone:Gold);
            Band(h-baseH-unit*.11f,unit*.06f,1.09f,jp?Black:Gold);
            Band(h-baseH-unit*.05f,unit*.05f,1.12f,shaft);

            if(east || jp)
            {
                // Through beams at alternating levels with projecting bearing blocks.
                Band(h-baseH,unit*.165f,1.19f,east?Jade:Nut,4);
                for(int i=0;i<2;i++)
                {
                    var side=i==0?x:z;var other=i==0?z:x;
                    float arm=jp?.83f:1.11f;
                    var p=start+Up*(h-unit*(.38f-i*.16f));
                    Box(p,side*w*arm*2,Up*unit*.165f,other*w*.46f,east?Red:Cedar);
                    foreach(int s in Signs)
                    {
                        var end=p+side*(w*(arm-.18f)*s);
                        Box(end,side*w*.28f,Up*unit*.246f,other*w*.61f,east?Jade:Nut);
                        Box(end+side*(s*.181f*w),side*w*.024f,Up*unit*.12f,other*w*.38f,east?Gold:Black);
                        if(east)
                        {
                            Bar(p+side*(s*w*.36f)-Up*unit*.32f,end,w*.244f,unit*.151f,Jade);
                            Box(end+Up*unit*(.194f-i*.082f),side*w*.41f,Up*unit*(.17f-i*.08f),other*w*.62f,Red);
                        }
                        else
                        {
                            var peg=start+side*(w*.48f*s)+Up*(h-1.04f*unit);
                            Box(peg,side*w*.16f,Up*unit*.134f,other*w*.25f,Nut);
                        }
                    }
                }
                Band(h-unit*.134f,unit*.134f,1.59f,east?Jade:Black,4);
                if(east) Band(baseH*1.72f,unit*.028f,1.025f,Gold);
                return;
            }
            if(goth)
            {
                int n=f.style==1?8:4;
                for(int k=0;k<n;k++)
                {
                    float angle=2*Mathf.PI*k/n;
                    var u=x*Mathf.Cos(angle)+z*Mathf.Sin(angle);
                    var l=start+u*(w*.489f)+Up*baseH;
                    var r=l+Up*(h-2*baseH);
                    Tube(l,r,w*.133f,Stone,12);
                    Tube(l,l+Up*unit*.18f,w*.155f,Dark);
                    Tube(r-Up*unit*.13f,r,w*.156f,Dark);
                    Bar(r,r+u*w*.29f+Up*unit*.41f,w*.16f,unit*.17f,Stone);
                }
                Band(h-baseH,unit*.23f,1.22f,Stone,8);
                Band(h-unit*.39f,unit*.19f,1.49f,Stone,8);
                Band(h-unit*.20f,unit*.08f,1.57f,Dark,8);
                Band(h-unit*.12f,unit*.12f,1.79f,Stone,8);
                Band(baseH*.82f,baseH*.17f,1.49f,Stone,8);
                return;
            }

            // Recessed vertical ribs stop at the stepped capital, independent of height.
            float length=h-baseH*2-unit*.25f;
            int nRibs=faces==4?4:8;
            for(int i=0;i<nRibs;i++)
            {
                float a=(i+(faces==8?.5f:0))*Mathf.PI*2/nRibs;
                var u=x*Mathf.Cos(a)+z*Mathf.Sin(a);var v=Vector3.Cross(Up,u);
                float radius=faces==8?.46f:.496f;
                for(int j=-1;j<=1;j++)
                {
                    float len=length-unit*.25f*Mathf.Abs(j);
                    var q=start+u*(w*radius)+v*(w*j*(faces==4?.26f:.11f))+Up*h*.5f;
                    Box(q,v*w*.051f,Up*len,u*w*.049f,classic?Stone:Gold);
                    Box(q+Up*(len*.5f),v*w*.081f,Up*unit*.12f,u*w*.061f,classic?Stone:Gold);
                }
            }
            Band(h-baseH,unit*.26f,1.10f,shaft);
            Band(h-unit*.36f,unit*.079f,1.29f,Gold);
            Band(h-unit*.281f,unit*.171f,1.39f,shaft);
            Band(h-unit*.11f,unit*.11f,1.58f,classic?Stone:Gold,4);
        }
    }
}
