using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace NaRoom
{
    internal sealed partial class FixtureMesh
    {
        bool tileBatch;
        int surfaceId;
        readonly Dictionary<int,int> slopes=new Dictionary<int,int>();
        int TileSlot=>Chinese?PanGrey:PanSilver;
        static int RoofTone(int mat)
        {
            switch(mat)
            {
                case Smoke:return 0;
                case Kawara:return 1;
                case Glaze:return 2;
                case Red:return 3;
                case Nut:return 4;
                case Cedar:return 5;
                case Jade:return 6;
                case Gold:return 7;
                case Stone:return 8;
                case Black:return 9;
                case Wood:return 10;
                default:return 11;
            }
        }
        // Planar texture coordinates keep the pan tile widths constant all
        // the way up a tapering hip, even at the last triangular facet.
        void MapTiles(int first,Vector3 startPoint,Vector3 along,Vector3 inward,float width,float depth)
        {
            for(int i=first;i<points.Count;i++)
            {
                var p=points[i]-startPoint;
                uv[i]=new Vector2(Vector3.Dot(p,along)/width,Vector3.Dot(p,inward)/depth)*.5f;
                slopes[i]=surfaceId;
            }
        }

        // Share vertices inside a slope, but never across a ridge, sharp bevel
        // or UV seam. Trim uses hard normals and palette centres.
        Mesh BakeTiles(Mesh mesh)
        {
            var keys=new Dictionary<(Vector3,Vector2,Vector3Int,int),int>();
            var pos=new List<Vector3>();
            var tex=new List<Vector2>();
            var sub=new List<List<int>>();
            foreach(var group in faces)
            {
                var list=new List<int>(group.Value.Count);
                sub.Add(list);
                for(int i=0;i<group.Value.Count;i+=3)
                {
                    int j=group.Value[i];
                    var n=Vector3.Cross(points[j+1]-points[j],points[j+2]-points[j]).normalized;
                    var hard=Vector3Int.RoundToInt(n*1024);
                    for(int k=0;k<3;k++)
                    {
                        int at=group.Value[i+k];
                        bool soft=slopes.TryGetValue(at,out int id);
                        var key=(points[at],uv[at],soft?Vector3Int.zero:hard,id);
                        if(!keys.TryGetValue(key,out int index))
                        {
                            keys.Add(key,index=pos.Count);
                            pos.Add(points[at]);tex.Add(uv[at]);
                        }
                        list.Add(index);
                    }
                }
            }
            mesh.indexFormat=pos.Count>65534?IndexFormat.UInt32:IndexFormat.UInt16;
            mesh.SetVertices(pos);mesh.SetUVs(0,tex);mesh.subMeshCount=sub.Count;
            for(int i=0;i<sub.Count;i++) mesh.SetTriangles(sub[i],i,false);
            mesh.RecalculateBounds();mesh.RecalculateNormals();mesh.RecalculateTangents();
            return mesh;
        }

        // Open-backed strip. The hidden face lies against the timber beneath it.
        void Fillet(Vector3 a,Vector3 b,Vector3 outwards,float width,float height,int mat)
        {
            var y=Up*(height*.5f);var d=outwards*width;
            Quad(a+d+y,b+d+y,b+d-y,a+d-y,a-outwards,mat);
            Quad(a+y,b+y,b+d+y,a+d+y,a-Up,mat);
            Quad(a-y,b-y,b+d-y,a+d-y,a+Up,mat);
        }

        void TiledEave(Func<float,Vector3> pt,Func<float,Vector3> foot,Vector3 dir,Vector3 normal,
            float length,bool rafters,bool ornaments,float pitch=.23f,List<float> knots=null)
        {
            int count=Mathf.Clamp(Mathf.RoundToInt(length/pitch),1,260);
            float unit=length/count;
            int segments=Mathf.Clamp(Mathf.CeilToInt(length/.75f),1,24);
            if(knots!=null) segments=knots.Count-1;
            for(int j=0;j<segments;j++)
            {
                float u=knots==null?(float)j/segments:knots[j],v=knots==null?(float)(j+1)/segments:knots[j+1];
                var a=pt(u);var b=pt(v);
                var lower=a-Up*.134f;var end=b-Up*.134f;
                Quad(a,b,end,lower,a-normal,EaveWood);
                Quad(lower,end,foot(v),foot(u),a+Up,EaveWood);
                Fillet(a-Up*.04f,b-Up*.04f,normal,.022f,.075f,Chinese?Glaze:Smoke);
                var q=normal*.003f-Up*.098f;
                Quad(a+q,b+q,b+q-Up*.018f,a+q-Up*.018f,a-normal,Chinese?Gold:Cedar);
            }
            float radius=Mathf.Min(.057f,unit*.317f);
            for(int i=0;i<count;i++)
            {
                float u=(i+.5f)/count;
                var c=pt(u);
                if(rafters)
                {
                    var w=dir*Mathf.Min(.041f,unit*.245f);
                    var a=foot(u)-Up*.016f;var b=c-Up*.148f+normal*.036f;
                    var h=Up*.034f;
                    Quad(a-w-h,a+w-h,b+w-h,b-w-h,b+Up,EaveWood);
                    foreach(int k in Signs) Quad(a+w*k-h,b+w*k-h,b+w*k+h,a+w*k+h,b-w*k,EaveWood);
                    Quad(b-w-h,b+w-h,b+w+h,b-w+h,b-normal,Chinese?Jade:Stone);
                }
                if(!ornaments) continue;
                // Short real clay rolls break the silhouette. The baked roof
                // takes over behind them. The roundel relief faces outwards.
                Vector3 rim=c+normal*.049f;
                Vector3 V(int k)
                {
                    float t=k*Mathf.PI*.25f;
                    return (dir*Mathf.Cos(t)+Up*Mathf.Sin(t))*radius;
                }
                int first=points.Count;
                for(int k=1;k<7;k++) Tri(rim+V(0),rim+V(k),rim+V(k+1),rim-normal,FasciaAtlas);
                float slot=(Japanese?2:0)+(i%3==1?1:0);
                for(int j=first;j<points.Count;j++)
                {
                    var d=(points[j]-rim)/(radius*2.32f);
                    uv[j]=new Vector2((slot+.5f+Vector3.Dot(d,dir))*.25f,.75f+d.y*.5f);
                }
                for(int k=0;k<4;k++)
                {
                    var a=V(k);var b=V(k+1);var inner=c-normal*.104f+Up*.014f;
                    Tri(rim+a,rim+b,inner,c,Chinese?Kawara:Smoke);
                }
                // Shadow under the projecting clay lip.
                Quad(rim-dir*radius,rim+dir*radius,c+dir*radius-Up*radius,c-dir*radius-Up*radius,c+Up,Smoke);
            }
        }
    }
}
