using System;
using UnityEngine;

namespace NaRoom
{
    internal sealed partial class FixtureMesh
    {
        // Bound roofs measure their eave from the outside of the wall.
        internal static int Eaves(Fixture roof)=>roof.overhang+(roof.roofScope!=0?Layout.Half:0);
        bool Chinese=>f.craft==Craft.Jiangnan;
        bool Japanese=>f.craft==Craft.Kyoto;
        bool Eastern=>Chinese || Japanese;
        bool Gothic=>f.craft==Craft.Gothic;
        bool Deco=>f.craft==Craft.Deco;
        int EaveWood=>Chinese?Red:Japanese?Nut:Deco?Jade:Gothic?Plum:Stone;
        int RoofMat=>Chinese?Smoke:Japanese?Kawara:Deco?Copper:Welsh;

        void RoofAssembly(Layout plan,bool physical)
        {
            if(plan.UsesRoofContour(f))
            {
                ContourRoof(plan,physical);
                return;
            }
            tileBatch=Eastern && !physical && wire==null;
            var bays=plan.RoofBays(f);
            // A 100 mm ceiling can be hidden in the editor. A perimeter plate
            // bears directly on each wall even with the ceiling hidden.
            if(f.elevation==Layout.Height+100)
            {
                // Default beams finish at wall height. Fit a bearing plate
                // across the hidden ceiling layer above a supported veranda.
                if(f.roofScope<0)
                foreach(var part in plan.Porches())
                {
                    var b=part.beam;
                    int top=b.elevation+b.height;
                    if(top>=f.elevation) continue;
                    float y=(top+f.elevation)*.0005f;
                    bool along=b.z==b.endZ;
                    float lo=part.strip.Low(along)*.001f,hi=part.strip.High(along)*.001f;
                    Vector3 At(float t)=>along?new Vector3(t,y,b.z*.001f):new Vector3(b.x*.001f,y,t);
                    Bar(At(lo),At(hi),b.width*.0009f,(f.elevation-top)*.001f+.004f,f.Dressed?EaveWood:Dark);
                }
                foreach(var w in plan.walls)
                {
                    if(w.free || !w.Exterior && f.roofScope<=0) continue;
                    if(f.roofScope>0 && w.minus!=f.roofScope && w.plus!=f.roofScope) continue;
                    if(f.roofScope==0 && (w.line<Math.Min(w.vertical?f.x:f.z,w.vertical?f.endX:f.endZ)-f.overhang ||
                        w.line>Math.Max(w.vertical?f.x:f.z,w.vertical?f.endX:f.endZ)+f.overhang)) continue;
                    int lo=Math.Max(w.a-Layout.Half,Math.Min(w.vertical?f.z:f.x,w.vertical?f.endZ:f.endX)-Eaves(f));
                    int hi=Math.Min(w.b+Layout.Half,Math.Max(w.vertical?f.z:f.x,w.vertical?f.endZ:f.endX)+Eaves(f));
                    if(hi<=lo) continue;
                    var along=w.vertical?Vector3.forward:Vector3.right;
                    var n=w.vertical?Vector3.right:Vector3.forward;
                    var level=n*(w.line*.001f)+Up*(Layout.Height*.001f);
                    var p=level+along*(lo*.001f);
                    var q=level+along*(hi*.001f);
                    Bar(p+Up*.058f,q+Up*.058f,.17f,.122f,f.Dressed?EaveWood:Dark);
                    if(Rich && !physical && f.Dressed)
                        Bar(p+Up*.025f,q+Up*.025f,.185f,.023f,Japanese?Black:Gothic?Dark:Gold);
                }
            }
            foreach(var island in RoofNet.Islands(bays,Eaves(f)))
            {
                if(island.bays.Count>1)
                {
                    JoinedRoof(island,Rich && !physical);
                    continue;
                }
                var bay=island.bays[0];
                float e=island.eave*.001f;
                float x=(bay.x1-bay.x0)*.0005f+e,z=(bay.z1-bay.z0)*.0005f+e;
                var mid=new Vector3((bay.x0+bay.x1)*.0005f,f.elevation*.001f,(bay.z0+bay.z1)*.0005f);
                bool turn=bays.Count==1?f.RidgeAlongZ:(z>x)^f.reverse;
                if(!f.Dressed) Roof(mid,x,z,turn);
                else
                {
                    var l=turn?Vector3.forward:Vector3.right;
                    var d=turn?Vector3.right:Vector3.forward;
                    float half=turn?z:x,run=turn?x:z;
                    float h=f.height*.001f;
                    if(bays.Count>1 && f.style!=0) h=Mathf.Min(h,Mathf.Min(x,z)*1.11f);
                    if(f.style==0) FlatCoping(mid,l*half,d*run,h,Rich && !physical);
                    else PitchedRoof(mid,l,d,half,run,h,Rich && !physical,e);
                }
            }
        }

        void FlatCoping(Vector3 mid,Vector3 l,Vector3 d,float h,bool fine)
        {
            Box(mid+Up*h*.5f,2*l,h*Up,2*d,EaveWood);
            var c=mid+Up*h;
            Box(c-Up*.004f,2*l,Up*.017f,2*d,Eastern?Smoke:Deco?Copper:Dark);
            void Rim(Vector3 a,Vector3 b)
            {
                if(f.detail) Bar(a+Up*.09f,b+Up*.09f,.098f,.18f,EaveWood);
                if(!fine) return;
                Bar(a-Up*h*.27f,b-Up*h*.27f,.04f,Mathf.Min(h*.3f,.043f),Japanese?Black:Gold);
                Bar(a-Up*h*.73f,b-Up*h*.73f,.055f,Mathf.Min(h*.19f,.028f),Dark);
                if(!f.detail) return;
                Bar(a+Up*.17f,b+Up*.17f,.149f,.048f,Deco?Gold:Eastern?Kawara:Stone);
                if(Eastern) Tube(a+Up*.208f,b+Up*.208f,.048f,Smoke,10);
                if(Deco)
                {
                    Bar(a+Up*.055f,b+Up*.055f,.126f,.015f,Gold);
                    var q=(a+b)*.5f;
                    for(int i=0;i<3;i++)
                    {
                        var v=(b-a)*(.215f-.054f*i);
                        Bar(q-v+Up*(.22f+.046f*i),q+v+Up*(.22f+.046f*i),.119f,.049f,Jade);
                    }
                }
            }
            Rim(c-l-d,c+l-d);Rim(c+l-d,c+l+d);Rim(c+l+d,c-l+d);Rim(c-l+d,c-l-d);
        }

        // A patch spans a wide eave and a narrower ridge. U is normalised
        // across the current row, V runs from the eave to the ridge.
        sealed class Pitch
        {
            internal Vector3 origin,along,inward;
            internal float half,run,h,ratio,bend,flare,kick,knee=1;
            internal bool hipEnd;
            internal float Width(float v)=>half*Mathf.Lerp(1,ratio,Mathf.Min(1,v/knee));
            internal float Rise(float v)=>h*v*(1-bend+bend*v);
            internal Vector3 P(float u,float v)
            {
                float side=Mathf.Abs(u);
                float corner=flare*Mathf.Pow(side,5f)*(1-v)*(1-v);
                float ridge=kick*Mathf.Pow(hipEnd?1:side,6f)*v*v*v*v;
                return origin+inward*(v*run)+along*(u*Width(v))+Up*(Rise(v)+corner+ridge);
            }
            internal Vector3 Course(float horizontal,float v)
                =>P(Mathf.Clamp(horizontal/Mathf.Max(Width(v),.00001f),-1,1),v);
        }

        void PitchedRoof(Vector3 mid,Vector3 l,Vector3 d,float half,float run,float h,bool fine,float e)
        {
            bool hip=f.style==3,point=f.style==4,shed=f.style==1;
            bool irimoya=Japanese && hip;
            float knee=irimoya?.5f:1;
            float ratio=point?0:hip?Mathf.Clamp(1-run/half*(irimoya?.54f:Chinese?.69f:1),irimoya?.44f:.18f,.84f):1;
            float bend=Chinese?.58f:Japanese?.37f:0;
            float small=Mathf.Min(1,Mathf.Min(half,run)*.54f,h*.88f);
            float curl=small*(Chinese?.42f:Japanese?.154f:0);
            float kick=point || shed?0:small*(Chinese?.231f:Japanese?.072f:0);
            float inset=Mathf.Max(0,Mathf.Min(e-.07f,Mathf.Min(half,run)*.69f));
            var deck=mid+Up*.147f;
            Box(mid+Up*.034f,l*((half-inset)*2),Up*.068f,d*((run-inset)*2),EaveWood);
            Pitch Slope(int s)=>new Pitch{origin=deck+d*(s*run),along=l,inward=-s*d,half=half,run=shed?run*2:run,
                h=h,ratio=ratio,bend=bend,flare=curl,kick=kick,knee=knee};
            var front=Slope(-1);
            var back=shed?null:Slope(1);
            Cover(front,inset,fine);
            if(!shed) Cover(back,inset,fine);
            foreach(int s in Signs)
            {
                // End faces of a Japanese hip-and-gable stop below the main ridge.
                // Compute their boundary from the main slopes so corners cannot open.
                if(hip || point)
                {
                    var side=new Pitch{origin=deck+l*(s*half),along=d,inward=-s*l,half=run,
                        run=half*(1-ratio),h=front.Rise(knee),ratio=1-knee,
                        bend=bend*knee/(1-bend+bend*knee),flare=curl,kick=kick*Mathf.Pow(knee,4),hipEnd=true};
                    Cover(side,inset,fine,front,back,s,knee);
                    if(irimoya) Gable(front,back,s,knee,mid,fine);
                    if(f.detail && (fine || tileBatch))
                    {
                        HipRoll(front,s,knee);HipRoll(back,s,knee);
                    }
                }
                else Gable(front,back,s,0,mid,fine);
            }
            if(shed)
            {
                var a=front.P(-1,1);var b=front.P(1,1);
                Quad(a,b,b-Up*(h+.147f),a-Up*(h+.147f),mid-d*run,EaveWood);
            }
            if(!point && f.detail && (fine || tileBatch)) Ridge(front,l,small);
            if(point && f.detail && fine) Pinnacle(front.P(0,1),small);
        }

        void Cover(Pitch p,float inset,bool fine,Pitch primary=null,Pitch rear=null,int sign=0,float knee=1)
        {
            int n=Mathf.Clamp(Mathf.RoundToInt(2*p.half/(Eastern?.23f:.46f)),2,260);
            int rows=Eastern?(fine?10:6):2;
            if(primary!=null && knee<1 && Eastern) rows/=2;
            Vector3 At(float u,float v)
            {
                if(primary==null) return p.P(u,v);
                var basePt=p.P(u,v);
                // Interpolate the two shared edges, including the curved flip at the eave.
                var match=(u<0?primary:rear).P(sign,v*knee);
                // At the cut below an irimoya gable, the whole top row must
                // land on its straight sill. Otherwise the middle dips away.
                float weight=Mathf.Pow(Mathf.Abs(u),5);
                if(knee<1) weight=Mathf.Lerp(weight,1,v*v*v*v);
                basePt.y=Mathf.Lerp(p.origin.y+p.Rise(v)+p.kick*Mathf.Pow(v,4),match.y,weight);
                return basePt;
            }
            int cols=Eastern?(fine?Mathf.Clamp(Mathf.CeilToInt(p.half*2/.75f),1,24):8):2;
            surfaceId++;
            float pitch=p.half*2/n;
            float course=p.run/Mathf.Max(1,Mathf.RoundToInt(p.run/.33f));
            for(int j=0;j<rows;j++)
            for(int i=0;i<cols;i++)
            {
                float u=(float)i*2/cols-1,w=(float)(i+1)*2/cols-1,v=(float)j/rows,t=(float)(j+1)/rows;
                var a=At(u,v);var b=At(w,v);var c=At(w,t);var d=At(u,t);
                int first=points.Count;
                Quad(a,b,c,d,(a+b+c+d)*.25f-Up,tileBatch?TileSlot:RoofMat);
                if(tileBatch) MapTiles(first,p.origin-p.along*p.half,p.along,p.inward,pitch,course);
                if(RoofMat==Welsh)
                    for(int k=first;k<points.Count;k++)
                    {
                        var q=points[k]-p.origin;
                        uv[k]=new Vector2(Vector3.Dot(q,p.along)*.193f,.018f+Vector3.Dot(q,p.inward)*.889f/p.run);
                    }
            }
            var outward=-p.inward;
            Vector3 Under(float t)=>p.origin-Up*.141f+p.along*(t*(p.half-inset))+p.inward*inset;
            if(tileBatch && fine)
            {
                TiledEave(t=>At(t*2-1,0),t=>Under(t*2-1),p.along,outward,p.half*2,inset>.115f,f.detail,pitch);
                return;
            }
            for(int i=0;i<cols;i++)
            {
                float u=(float)i*2/cols-1,w=(float)(i+1)*2/cols-1;
                var a=At(u,0);var b=At(w,0);
                var a2=a-Up*.13f;var b2=b-Up*.13f;
                Quad(a,b,b2,a2,p.origin+p.inward,EaveWood);
                Quad(a2,b2,Under(w),Under(u),p.origin+Up,EaveWood);
                if(!fine) continue;
                Bar(a-Up*.036f,b-Up*.036f,.055f,.068f,Deco?Gold:Dark);
                Bar(a-Up*.102f,b-Up*.102f,.055f,.021f,Gothic?Bronze:Deco?Jade:Stone);
            }
            if(!fine || !Deco) return;
            for(int i=0;i<n;i++)
            {
                float offset=((i+.5f)*2/n-1)*p.half;
                float end=p.ratio>=1 || Mathf.Abs(offset)<=p.ratio*p.half?1:
                    (p.half-Mathf.Abs(offset))/(p.half*(1-p.ratio))*p.knee;
                if(end>.009f) Bar(p.Course(offset,0),p.Course(offset,end),.025f,.034f,Patina);
            }
        }


        void Gable(Pitch front,Pitch rear,int s,float from,Vector3 mid,bool fine)
        {
            var face=front.along*s;
            float baseY=front.P(s,from).y;
            var peak=front.P(s,1);
            int fill=Chinese || Japanese || Gothic?Stone:Deco?Jade:Trim;
            void Half(Pitch p)
            {
                int n=Eastern?Mathf.RoundToInt((1-from)*(fine?10:6)):1;
                for(int i=0;i<n;i++)
                {
                    float u=Mathf.Lerp(from,1,(float)i/n),v=Mathf.Lerp(from,1,(i+1f)/n);
                    var a=p.P(s,u);var b=p.P(s,v);
                    var a0=a;var b0=b;
                    a0.y=b0.y=from>0?baseY:mid.y;
                    Quad(a,b,b0,a0,mid,fill);
                    if(!fine)
                    {
                        if(tileBatch)
                        {
                            var off=face*.008f;
                            Quad(a+off,b+off,b+off-Up*.093f,a+off-Up*.093f,mid,EaveWood);
                        }
                        continue;
                    }
                    Fillet(a,b,face,.068f,.122f,EaveWood);
                    Quad(a+face*.07f-Up*.041f,b+face*.07f-Up*.041f,b+face*.07f-Up*.024f,
                        a+face*.07f-Up*.024f,a-face,Japanese?Stone:Gold);
                    if(f.detail)
                    {
                        Fillet(a+Up*.061f,b+Up*.061f,face,.079f,.056f,Eastern?Smoke:Dark);
                        Quad(a,b,b+Up*.089f,a+Up*.089f,a+face,Eastern?Smoke:Dark);
                    }
                    if(i<n-1 && Japanese && b.y-baseY>.08f)
                        Bar(b0+face*.012f,b+face*.012f,.045f,.051f,Nut);
                }
            }
            Half(front);if(rear!=null) Half(rear);
            if(!fine && !tileBatch)return;
            var left=front.P(s,from);var right=rear!=null?rear.P(s,from):peak;
            right.y=left.y;
            Bar(left+face*.016f,right+face*.016f,.091f,.088f,EaveWood);
            var foot=peak;foot.y=left.y;
            if(peak.y>foot.y+.02f) Bar(foot+face*.035f,peak+face*.035f,.128f,.076f,EaveWood);
            if(!fine)return;
            if(rear!=null && peak.y>foot.y+.3f)
            {
                var v=Vector3.Lerp(foot,peak,.65f);
                foreach(var end in new[]{left,right}) Bar(Vector3.Lerp(foot,end,.43f)+face*.042f,v+face*.042f,.052f,.061f,EaveWood);
                if(Gothic || Japanese)
                {
                    var center=Vector3.Lerp(foot,peak,.33f);
                    Tube(center+face*.056f,center+face*.107f,.113f,Dark,16);
                    Tube(center+face*.106f,center+face*.12f,.066f,Japanese?Stone:Gold,12);
                }
            }
        }
    }
}
