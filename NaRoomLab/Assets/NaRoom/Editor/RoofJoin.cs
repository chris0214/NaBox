using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace NaRoom
{
    internal sealed partial class FixtureMesh
    {
        // A single skin and a single eave loop per connected building. The
        // collision mesh uses the same distance field with fewer bend samples.
        void JoinedRoof(RoofNet.Island island,bool fine)
        {
            var net=new RoofNet(island,f,fine);
            float floor=f.elevation*.001f;
            float span=f.height*.001f;
            float bend=Chinese?.56f:Japanese?.36f:0;
            int surface=tileBatch?TileSlot:f.Dressed?RoofMat:Tile;
            int wood=f.Dressed?EaveWood:Dark;
            bool flat=f.style==0,shed=f.style==1;
            float kick=flat || shed?0:Mathf.Min(1,span*.7f,net.height*.5f)*(Chinese?.37f:Japanese?.144f:0);
            float radius=Mathf.Min(2.24f,net.height*.9f);
            Vector3 XZ(Vector2 p)=>new Vector3(p.x,0,p.y);
            Vector3 Base(Vector2 v)=>XZ(net.World(v))+Up*floor;
            float Elevation(Vector2 v,float distance)
            {
                if(flat)return span;
                float d=shed?(f.RidgeAlongZ?v.x/net.lengthX:v.y/net.lengthZ):Mathf.Clamp01(distance/net.height);
                float y=.147f+span*d*(1-bend+bend*d);
                if(kick>0)
                {
                    float near=radius*radius;
                    foreach(var tip in net.tips)near=Mathf.Min(near,(v-tip).sqrMagnitude);
                    float t=1-Mathf.Sqrt(near)/radius;
                    y+=kick*t*t*t;
                }
                return y;
            }
            Vector3 Top(Vector2 v,float distance=0)=>Base(v)+Up*Elevation(v,distance);
            void Paint(int first,Vector3 startPoint,Vector3 along,Vector3 inward,float pitch)
            {
                if(tileBatch) MapTiles(first,startPoint,along,inward,pitch,.33f);
                else if(surface==Welsh)
                    for(int i=first;i<points.Count;i++)
                    {
                        var p=points[i]-startPoint;
                        uv[i]=new Vector2(Vector3.Dot(p,along)*.193f,.018f+Vector3.Dot(p,inward)*.889f/Mathf.Max(.5f,net.height));
                    }
            }
            // The timber soffit comes in towards the walls instead of dropping
            // a tall vertical board at every upturned corner. Mitre both ends.
            float inset=tileBatch && fine && !flat?
                Mathf.Min(.62f,island.eave*.00082f,.4f*net.floor.Min(r=>Mathf.Min(r.width,r.height))):0;
            Vector3 Deck(Vector2 p)
            {
                var q=Base(p);
                if(inset>0)
                    foreach(var e in net.outline)
                        if(Mathf.Abs(e.face.D(p))<.0001f && p[1-e.face.axis]>=e.a-.0001f && p[1-e.face.axis]<=e.b+.0001f)
                            q+=XZ(e.face.Inward)*inset;
                return q;
            }
            var axis=f.RidgeAlongZ?Vector3.forward:Vector3.right;
            var slope=f.RidgeAlongZ?Vector3.right:Vector3.forward;
            foreach(var rect in net.floor)
            {
                var a=rect.min;var b=new Vector2(rect.xMax,rect.yMin);var c=rect.max;var d=new Vector2(rect.xMin,rect.yMax);
                Quad(Deck(a),Deck(b),Deck(c),Deck(d),Deck(a)+Up,wood);
                if(flat || shed)
                {
                    int first=points.Count;
                    Quad(Top(a),Top(b),Top(c),Top(d),Base(a)-Up,flat?(f.Dressed?RoofMat:Dark):surface);
                    if(shed) Paint(first,Base(Vector2.zero),axis,slope,.23f);
                }
            }

            var ids=new Dictionary<RoofNet.Plane2,int>();
            foreach(var panel in net.panels)
            {
                var face=panel.face;
                Vector3 V(Vector2 v)=>Top(v,face.D(v));
                var c=V(panel.Center);
                var verts=panel.v;
                int first=points.Count;
                if(verts.Count==3) Tri(V(verts[0]),V(verts[1]),V(verts[2]),c-Up,surface);
                else for(int i=0;i<verts.Count;i++)
                    Tri(c,V(verts[i]),V(verts[(i+1)%verts.Count]),c-Up,surface);
                if(!ids.TryGetValue(face,out int group)) ids.Add(face,group=ids.Count+1);
                surfaceId=group;
                var edge=net.outline.Find(e=>e.face.Equals(face));
                float width=edge!=null?edge.Width/net.scale[1-face.axis]:0;
                var dir=face.axis==0?Vector3.forward:Vector3.right;
                var origin=edge!=null?Base(edge.At(0)):Base(face.Inward*(face.line*face.sign));
                Paint(first,origin,dir,XZ(face.Inward),width>.1f?width/Mathf.Clamp(Mathf.RoundToInt(width/.23f),1,260):.23f);
            }
            foreach(var edge in net.outline)
            {
                var dir=edge.face.axis==0?Vector3.forward:Vector3.right;
                var outward=-XZ(edge.face.Inward);
                var lo=edge.At(0);var hi=edge.At(1);
                float length=edge.Width/net.scale[1-edge.face.axis];
                var footA=Deck(lo);var footB=Deck(hi);
                Vector3 Lower(float t)=>Vector3.Lerp(footA,footB,t);
                Vector3 Lip(float t)=>Top(Vector2.Lerp(lo,hi,t));
                var a=Lip(0);var b=Lip(1);
                // Match every breakpoint of the roof skin at the eave.
                var knots=new List<float>{0,1};
                foreach(var panel in net.panels)
                foreach(var v in panel.v)
                {
                    if(Mathf.Abs(edge.face.D(v))>.00056f)continue;
                    float t=(v[1-edge.face.axis]-edge.a)/edge.Width;
                    if(t>0 && t<1) knots.Add(t);
                }
                knots.Sort();
                for(int i=knots.Count-1;i>0;i--)
                    if((knots[i]-knots[i-1])*length<.00025f) knots.RemoveAt(i==knots.Count-1?i-1:i);
                if(tileBatch && fine && !flat && edge.cut!=0)
                {
                    TiledEave(Lip,Lower,dir,outward,length,inset>.105f,f.detail,.23f,knots);
                }
                else
                {
                    for(int i=1;i<knots.Count;i++)
                    {
                        var c=Lip(knots[i-1]);var d=Lip(knots[i]);
                        Quad(c,d,Lower(knots[i]),Lower(knots[i-1]),c-outward,wood);
                        if(fine) Fillet(c-Up*.043f,d-Up*.043f,outward,.032f,.061f,Deco?Gold:Dark);
                    }
                    if(flat && f.detail)
                    {
                        Bar(a+Up*.09f,b+Up*.09f,.098f,.18f,wood);
                        if(fine) Bar(a+Up*.18f,b+Up*.18f,.136f,.046f,Deco?Gold:Dark);
                    }
                }
                if(edge.cut>=0) EndPanel(edge,dir,outward);
                if(fine && f.detail && Chinese && !flat && !shed && f.style!=2 && edge.face.axis==0)
                {
                    if(edge.startTip) Chiwei(a,(outward-dir).normalized,.325f);
                    if(edge.endTip) Chiwei(b,(outward+dir).normalized,.325f);
                }
            }

            void EndPanel(RoofNet.Edge edge,Vector3 along,Vector3 outwards)
            {
                // Above a Japanese half-hip only the triangular part is vertical.
                // The lower slope and both adjacent side sheets share its corners.
                float cut=edge.cut,run=edge.Width*.5f;
                var peak=Top(edge.At(.5f,cut),run);
                var baseMid=Top(edge.At(.5f,cut),cut);
                foreach(int k in Signs)
                {
                    Vector2 At(float d)=>edge.At(.5f+k*(run-d)/edge.Width,cut);
                    var end=Top(At(cut),cut);
                    // Reuse the exact knots of the clipped upper and lower skins
                    // so that the vertical gable still closes with trim disabled.
                    var marks=new List<float>{cut,run};
                    foreach(var panel in net.panels)
                    foreach(var v in panel.v)
                    {
                        if(Mathf.Abs(edge.face.D(v)-cut)>.00057f)continue;
                        float t=(v[1-edge.face.axis]-edge.a-run)*k;
                        if(t>.00015f && t<run-cut-.00015f) marks.Add(run-t);
                    }
                    marks.Sort();
                    float da=cut;
                    foreach(float db in marks)
                    {
                        if(db-da<.00015f)continue;
                        var a=Top(At(da),da);var b=Top(At(db),db);
                        var c=Top(At(db),cut);var d=Top(At(da),cut);
                        Quad(a,b,c,d,peak-outwards,Japanese || Gothic || Chinese?Stone:Trim);
                        da=db;
                        if(!fine)
                        {
                            if(tileBatch) Quad(a+outwards*.008f,b+outwards*.008f,
                                b+outwards*.008f-Up*.075f,a+outwards*.008f-Up*.075f,baseMid-outwards,wood);
                            continue;
                        }
                        Fillet(a,b,outwards,.07f,.125f,wood);
                        Fillet(a+Up*.071f,b+Up*.071f,outwards,.084f,.035f,Dark);
                        Quad(a,b,b+Up*.0885f,a+Up*.0885f,a+outwards,Dark);
                    }
                    if(fine || tileBatch)
                    {
                        Bar(baseMid,end,.122f,.105f,wood);
                        if(fine && Eastern)
                        for(int i=1;i<=3;i++)
                        {
                            float t=Mathf.Lerp(cut,run,i*.25f);var p=At(t);
                            var start=Top(p,cut);var finish=Top(p,t);
                            if(finish.y-start.y>.042f)
                                Bar(start+outwards*.017f,finish+outwards*.017f,.047f,.051f,wood);
                        }
                        if(fine && Japanese && run-cut>.55f)
                            Bar(Vector3.Lerp(baseMid,end,.54f)+outwards*.033f,Vector3.Lerp(baseMid,peak,.61f)+outwards*.033f,
                                .075f,.071f,wood);
                    }
                }
                if(fine || tileBatch)Bar(baseMid+outwards*.036f,peak+outwards*.036f,.118f,.079f,wood);
                if(!f.detail || run-cut<.28f)return;
                if(!fine)
                {
                    if(tileBatch) SkyTip(peak,outwards,.72f);
                    return;
                }
                if(Japanese)
                {
                    float size=Mathf.Min(.423f,(run-cut)*.52f);
                    var p=peak+Up*.014f+outwards*.045f;
                    Stamp("Onigawara",p,along*size,Up*size,outwards*size,Smoke);
                    Stamp("OniMask",p,along*size,Up*size,outwards*size,Kawara);
                }
                else if(Chinese) Chiwei(peak,outwards,.72f);
            }

            if((!fine && !tileBatch) || flat || shed) return;
            var ridges=new Dictionary<Vector2Int,(Vector3 pos,Vector3 exit,int count)>();
            void Mark(Vector3 a,Vector3 b)
            {
                var k=Vector2Int.RoundToInt(new Vector2(a.x,a.z)*1000);
                ridges.TryGetValue(k,out var v);
                ridges[k]=(a,(a-b).normalized,v.count+1);
            }
            foreach(var seam in net.seams)
            {
                if(!seam.valley && !f.detail) continue;
                var a=Top(seam.a,seam.face.D(seam.a));var b=Top(seam.b,seam.face.D(seam.b));
                var path=b-a;
                if(path.sqrMagnitude<.000001f)continue;
                var side=Vector3.Cross(Up,path).normalized;
                float width=Mathf.Min(.105f,net.height*.059f);
                if(!fine)
                {
                    if(seam.ridge){Mark(a,b);Mark(b,a);}
                    var q=seam.valley?Up*.018f:seam.ridge?Up*.174f:Up*.077f;
                    foreach(int k in Signs)
                        Quad(a+q,b+q,b+side*(k*width)+Up*.01f,a+side*(k*width)+Up*.01f,
                            a-Up,seam.valley?Glaze:Smoke);
                    continue;
                }
                if(seam.valley)
                {
                    // A folded, open flashing follows the concave crease. Its
                    // centre stays below the two narrow turned-up edges.
                    var r=a+Up*.014f;var s=b+Up*.014f;
                    foreach(var k in Signs)
                    {
                        var lip=side*(k*width)+Up*width*.48f;
                        Quad(r,s,s+lip,r+lip,r-Up,Chinese?Glaze:Deco?Copper:Dark);
                        Quad(r+lip,s+lip,s+lip+Up*.024f,r+lip+Up*.024f,r+side*k,Japanese?Kawara:Dark);
                    }
                    continue;
                }
                float lift=seam.ridge?.125f:.065f;
                var y=Up*lift;
                foreach(int k in Signs)
                {
                    var w=side*(k*width);
                    Quad(a+w-Up*.048f,b+w-Up*.048f,b+w+y,a+w+y,a-w,Chinese && seam.ridge?Stone:Dark);
                    Quad(a+w+y,b+w+y,b+y+Up*.052f,a+y+Up*.052f,a-Up,Eastern?Smoke:Deco?Gold:Dark);
                    if(seam.ridge && Eastern)
                        Quad(a+w*1.025f+Up*.051f,b+w*1.025f+Up*.051f,b+w*1.025f+Up*.083f,
                            a+w*1.025f+Up*.083f,a-w,Chinese?Jade:Kawara);
                }
                if(seam.ridge){Mark(a,b);Mark(b,a);}
            }
            if(Chinese || f.style==4)
            foreach(var end in ridges.Values)
                if(end.count==1 && !ridges.Values.Any(v=>v.count==1 &&
                    (v.pos-end.pos).sqrMagnitude>.000001f && (v.pos-end.pos).sqrMagnitude<.36f))
                {
                    if(f.style==4) Pinnacle(end.pos,.47f);
                    else if(f.style!=2)
                    {
                        if(fine) Chiwei(end.pos,end.exit,.65f);
                        else SkyTip(end.pos,end.exit,.65f);
                    }
                }
        }
    }
}
