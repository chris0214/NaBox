using UnityEngine;

namespace NaRoom
{
    internal sealed partial class FixtureMesh
    {
        int Tread=>!f.Dressed?Wood:f.craft==Craft.Classical || f.craft==Craft.Gothic?Stone:Timber;
        int Nose=>f.craft==Craft.Kyoto?Nut:f.craft==Craft.Gothic?Dark:Gold;

        void DetailTread(Vector3 top,Vector3 side,Vector3 d,float width,float step,float going,float lip)
        {
            var edge=top-d*(going*.5f);
            Box(edge-Up*(lip*.41f),side*(width+.018f),Up*lip*.36f,d*.016f,Nose);
            if(f.craft!=Craft.Classical) return;
            void Carpet(float span,float offset,int mat,float t)
            {
                Box(top+side*offset+Up*t,side*span,Up*.006f,d*going,mat);
                Box(edge+side*offset-Up*(step*.5f)-d*(t+.01f),side*span,Up*step,d*.006f,mat);
            }
            Carpet(width*.62f,0,Runner,.002f);
            foreach(int s in Signs) Carpet(width*.013f,width*.28f*s,Gold,.003f);
            var rod=edge-Up*(step-.019f)-d*.03f;
            Tube(rod-side*width*.332f,rod+side*width*.332f,.009f,Gold,8);
        }

        // The landing and its flights share corner posts.
        readonly System.Collections.Generic.List<Vector3> newels=new System.Collections.Generic.List<Vector3>();
        void StyledRail(Vector3 a,Vector3 b,int panels,bool curved=false,bool last=true,bool first=true)
        {
            var dir=b-a;dir.y=0;
            float run=dir.magnitude;
            if(run<.001f) return;
            var along=dir/run;var side=Vector3.Cross(Up,along);
            bool classic=f.craft==Craft.Classical,east=f.craft==Craft.Jiangnan;
            bool jp=f.craft==Craft.Kyoto,goth=f.craft==Craft.Gothic;
            int rail=classic?Nut:goth?Dark:Timber;
            if(!curved) panels=Mathf.Clamp(Mathf.CeilToInt(run/(classic?.235f:jp?.28f:.51f)),1,28);
            Vector3 P(float u,float v)=>Vector3.LerpUnclamped(a,b,u)+Up*v;
            void Cross(float y,float w,float h,int mat)=>Bar(P(0,y),P(1,y),w,h,mat);
            Cross(.923f,.083f,.057f,rail);
            if(Rich)
            {
                Cross(.895f,.052f,.021f,Nose);
                Cross(.124f,.051f,.043f,rail);
                Cross(.15f,.032f,.011f,Nose);
            }
            for(int i=0;i<=panels;i++)
            {
                if(i==panels && !last) break;
                var q=P((float)i/panels,0);
                bool end=i==0 && first || i==panels && last;
                if(end)
                {
                    if(newels.Exists(v=>(v-q).sqrMagnitude<.0025f)) continue;
                    newels.Add(q);
                }
                if(classic && Rich)
                {
                    if(end) Insert(Newel,q,side,Up*.955f,along);
                    else Insert(Spindle,q+Up*.115f,side,Up*.916f,along);
                    continue;
                }
                float w=end?.086f:jp?.037f:.048f;
                Box(q+Up*.45f,side*w,Up*.97f,along*w,rail);
                if(!Rich) continue;
                if(end)
                {
                    Box(q+Up*.99f,side*.109f,Up*.11f,along*.109f,rail);
                    Box(q+Up*.997f,side*.115f,Up*.022f,along*.115f,Nose);
                    if(goth || east)
                    {
                        var bottom=q+Up*1.045f;
                        Tube(bottom,bottom+Up*.033f,.032f,Nose,8);
                        Tube(bottom+Up*.033f,bottom+Up*.071f,.046f,Nose,8);
                        Tube(bottom+Up*.071f,bottom+Up*.093f,.03f,Nose,8);
                    }
                }
                else if(!jp) Box(q+Up*.832f,side*.064f,Up*.043f,along*.064f,Nose);
            }
            if(!Rich || classic) return;
            for(int i=0;i<panels;i++)
            {
                Vector3 At(float u,float v)=>P((i+u)/panels,v);
                void L(float x,float y,float u,float v,int mat,float width=.023f)
                    =>Bar(At(x,y),At(u,v),width,width,mat);
                if(east)
                {
                    foreach(int sign in Signs)
                    {
                        float left=.5f-sign*.32f,right=.5f+sign*.32f;
                        float lo=.51f-sign*.35f,mid=.51f-sign*.12f;
                        L(left,lo,left,mid,Red);
                        L(left,mid,right,mid,Red);
                        L(right,mid,right,.51f,Red);
                        L(right,.51f,.5f+sign*.1f,.51f,Red);
                    }
                    L(.5f,.387f,.5f,.632f,Gold,.035f);
                }
                else if(jp)
                {
                    L(.5f,.14f,.5f,.91f,Cedar,.028f);
                    L(0,.71f,1,.71f,Nut);
                }
                else if(goth)
                {
                    L(.5f,.15f,.5f,.83f,Dark,.019f);
                    foreach(int s in Signs)
                    {
                        for(int j=0;j<6;j++)
                        {
                            float p=Mathf.PI*j/18,r=Mathf.PI*(j+1)/18;
                            L(.5f+s*(Mathf.Cos(p)-.5f),.51f+.42f*Mathf.Sin(p),
                                .5f+s*(Mathf.Cos(r)-.5f),.51f+.42f*Mathf.Sin(r),Dark);
                        }
                        L(.5f,.185f,.5f+s*.49f,.53f,Dark);
                    }
                    var q=At(.5f,.52f);
                    Tube(q-side*.021f,q+side*.021f,.048f,Gold,8);
                }
                else
                {
                    foreach(int s in Signs)
                    {
                        float edge=.5f+s*.39f;
                        L(.5f,.168f,edge,.517f,Gold);
                        L(edge,.517f,.5f,.873f,Gold);
                        L(.5f,.31f,.5f+s*.217f,.517f,Jade);
                        L(.5f+s*.217f,.517f,.5f,.73f,Jade);
                    }
                    L(.5f,.23f,.5f,.81f,Gold,.014f);
                }
            }
        }
    }
}
