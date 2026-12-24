using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace NaRoom
{
    internal sealed partial class FixtureMesh
    {
        // Model the existing joinery on its unfolded wall first. Subdivide at
        // common stations before wrapping. Simply moving the four corners of
        // the glass would leave a flat chord cutting through the room.
        struct PaneVertex
        {
            public Vector3 point,normal;
            public Vector2 tex;
            public PaneVertex Cut(PaneVertex b,float x)
            {
                float t=(x-point.x)/(b.point.x-point.x);
                var p=Vector3.LerpUnclamped(point,b.point,t);p.x=x;
                return new PaneVertex{point=p,normal=Vector3.LerpUnclamped(normal,b.normal,t).normalized,
                    tex=Vector2.LerpUnclamped(tex,b.tex,t)};
            }
        }

        void FollowOpening(Portal port)
        {
            var path=port.path;
            if(!path.free)return;
            Vector3 Map(Vector3 v)
            {
                var p=path.OnWall(v.x*1000,v.z*1000);
                return new Vector3((float)p.x*.001f,v.y,(float)p.z*.001f);
            }
            Vector3 Turn(Vector3 v,Vector3 n)
            {
                double t=Math.Max(0,Math.Min(1,v.x*1000/path.Length));
                var d=path.Direction(t);
                return new Vector3((float)(d.x*n.x-d.z*n.z),n.y,(float)(d.z*n.x+d.x*n.z));
            }
            float pitch=path.Length*.001f/path.Steps;
            if(wire!=null)
            {
                var old=wire.ToArray();wire.Clear();
                for(int i=0;i<old.Length;i+=2)
                {
                    var a=old[i];var b=old[i+1];var last=Map(a);
                    int count=Math.Max(1,Mathf.CeilToInt(Mathf.Abs(a.x-b.x)/pitch));
                    for(int j=1;j<=count;j++)
                    {
                        var pt=Map(Vector3.Lerp(a,b,j/(float)count));
                        Edge(last,pt);last=pt;
                    }
                }
                return;
            }
            if(path.bow==0)
            {
                foreach(var part in imported)
                    for(int i=0;i<part.normals.Length;i++)
                        part.normals[i]=Turn(points[part.start+i],part.normals[i]);
                if(polished!=null)for(int i=0;i<polished.Count;i++)
                {
                    var pair=polished[i];polished[i]=(pair.index,Turn(points[pair.index],pair.normal));
                }
                for(int i=0;i<points.Count;i++)points[i]=Map(points[i]);
                return;
            }
            var source=points.ToArray();var sourceUV=uv.ToArray();
            var smooth=new Vector3[source.Length];
            // Subdivision changes the vertex indices of imported details too.
            foreach(var part in imported)part.normals.CopyTo(smooth,part.start);
            imported.Clear();
            if(polished!=null)foreach(var v in polished)smooth[v.index]=v.normal;
            points.Clear();uv.Clear();
            polished=joinery?new List<(int,Vector3)>():null;
            var polygon=new PaneVertex[6];var next=new PaneVertex[6];
            int Clip(PaneVertex[] src,int size,PaneVertex[] dst,float at,bool above)
            {
                int n=0;
                for(int k=0;k<size;k++)
                {
                    var a=src[k];var b=src[(k+1)%size];
                    if(above?a.point.x>=at:a.point.x<=at)dst[n++]=a;
                    if((a.point.x<at && b.point.x>at) || (a.point.x>at && b.point.x<at))dst[n++]=a.Cut(b,at);
                }
                return n;
            }
            foreach(var group in faces.Values)
            {
                var indices=group.ToArray();group.Clear();
                for(int i=0;i<indices.Length;i+=3)
                {
                    int a=indices[i],b=indices[i+1],c=indices[i+2];
                    var normal=Vector3.Cross(source[b]-source[a],source[c]-source[a]);
                    if(normal.sqrMagnitude<1e-16f)continue;
                    normal/=normal.magnitude;
                    PaneVertex V(int k)=>new PaneVertex{point=source[k],tex=sourceUV[k],
                        normal=smooth[k].sqrMagnitude>.01f?smooth[k]:normal};
                    float low=Math.Min(source[a].x,Math.Min(source[b].x,source[c].x));
                    float high=Math.Max(source[a].x,Math.Max(source[b].x,source[c].x));
                    int first=Mathf.FloorToInt(low/pitch),last=Math.Max(first,Mathf.CeilToInt(high/pitch)-1);
                    void Add(PaneVertex v,Vector3 p)
                    {
                        polished?.Add((points.Count,Turn(v.point,v.normal)));
                        group.Add(points.Count);points.Add(p);uv.Add(v.tex);
                    }
                    for(int k=first;k<=last;k++)
                    {
                        polygon[0]=V(a);polygon[1]=V(b);polygon[2]=V(c);
                        int count=3;
                        if(last>first)
                        {
                            count=Clip(polygon,count,next,k*pitch,true);
                            count=Clip(next,count,polygon,(k+1)*pitch,false);
                        }
                        if(count<3)continue;
                        var start=Map(polygon[0].point);
                        for(int j=2;j<count;j++)
                        {
                            var u=Map(polygon[j-1].point);var v=Map(polygon[j].point);
                            if(Vector3.Cross(u-start,v-start).sqrMagnitude<1e-16f)continue;
                            Add(polygon[0],start);Add(polygon[j-1],u);Add(polygon[j],v);
                        }
                    }
                }
            }
        }
    }
}
