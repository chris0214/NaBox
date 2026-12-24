using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace NaRoom
{
    internal sealed partial class FixtureMesh
    {
        internal static readonly string[] CraftMaterials={
            "Lacquer","Cypress","Walnut","Ink","Jade","Gilt","RicePaper","Limestone","Oxide",
            "Ocean","Ruby","Honey","Sage","Corinthian","Ionic","Voussoirs","Shoji","Newel","Baluster","Velvet",
            "SmokeTile","Kawara","Glaze","CopperRoof","WelshSlate","Bronze","Plum",
            "GreyPanTile","SilverPanTile","CarvedFascia",
            "MillOak","MillWalnut","MillRose","MillRed","MillEnamel","MillJade","MillGraphite","MillBrass","MillGlass"
        };
        const int Red=11,Cedar=12,Nut=13,Black=14,Jade=15,Gold=16,Paper=17,Stone=18,Patina=19,
            Blue=20,Ruby=21,Amber=22,Green=23,Corinthian=24,Ionic=25,Vault=26,Shoji=27,Newel=28,Spindle=29,Runner=30;
        const int Smoke=31,Kawara=32,Glaze=33,Copper=34,Welsh=35,Bronze=36,Plum=37;
        const int PanGrey=38,PanSilver=39,FasciaAtlas=40;
        int Timber=>f.craft==Craft.Jiangnan?Red:f.craft==Craft.Kyoto?Cedar:f.craft==Craft.Deco?Jade:Nut;
        int FrameMat=>f.craft==Craft.Classical?Stone:f.craft==Craft.Gothic?Dark:Timber;

        // Imported details use their authored UVs and normals. Only the shaft
        // between the two fixed crowns is elongated when a column is resized.
        sealed class Source
        {
            internal Vector3[] points,normals;
            internal Vector2[] uv;
            internal int[] triangles;
        }
        readonly Dictionary<int,Source> sources=new Dictionary<int,Source>();
        readonly List<(int start,Vector3[] normals)> imported=new List<(int,Vector3[])>();
        void Insert(int slot,Vector3 at,Vector3 axisX,Vector3 axisY,Vector3 axisZ,
            float height=0,float originalHeight=0)
        {
            if(wire!=null) return;
            if(!sources.TryGetValue(slot,out var s))
            {
                string name=CraftMaterials[slot-11];
                var obj=AssetDatabase.LoadAssetAtPath<GameObject>(ModuleRoot+name+".obj");
                var filter=obj?obj.GetComponentInChildren<MeshFilter>():null;
                if(!filter || !filter.sharedMesh) throw new LayoutError("缺少构件模型 "+name);
                var m=filter.sharedMesh;
                s=new Source{points=m.vertices,normals=m.normals,uv=m.uv,triangles=m.triangles};
                if(s.uv.Length!=s.points.Length || s.normals.Length!=s.points.Length)
                    throw new LayoutError("请保留 "+name+" 的法线与贴图坐标。");
                sources.Add(slot,s);
            }
            if(!faces.TryGetValue(slot,out var list)) faces.Add(slot,list=new List<int>());
            int first=points.Count;
            float sx=axisX.magnitude,sy=axisY.magnitude,sz=axisZ.magnitude;
            var nx=axisX/(sx*sx);var ny=axisY.normalized;var nz=axisZ/(sz*sz);
            bool flip=Vector3.Dot(Vector3.Cross(axisX,axisY),axisZ)<0;
            var smooth=new Vector3[s.points.Length];
            const float startRing=.32f,endRing=2.76f;
            float section=originalHeight>0?(height-sy*(originalHeight-endRing+startRing))/(endRing-startRing):sy;
            for(int i=0;i<s.points.Length;i++)
            {
                var v=s.points[i];var n=s.normals[i];
                float y=v.y*sy,scale=sy;
                if(originalHeight>0 && v.y>startRing)
                {
                    if(v.y>=endRing) y=height-(originalHeight-v.y)*sy;
                    else { y=startRing*sy+(v.y-startRing)*section;scale=section; }
                }
                points.Add(at+axisX*v.x+ny*y+axisZ*v.z);
                uv.Add(s.uv[i]);
                smooth[i]=(nx*n.x+ny*(n.y/scale)+nz*n.z).normalized;
            }
            imported.Add((first,smooth));
            for(int k=0;k<s.triangles.Length;k+=3)
            {
                list.Add(first+s.triangles[k]);
                list.Add(first+s.triangles[flip?k+2:k+1]);
                list.Add(first+s.triangles[flip?k+1:k+2]);
            }
        }
    }
}
