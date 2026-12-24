using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace NaRoom
{
    internal static class ProfileMesh
    {
        static Vector2[] Loop(int[] xy)
        {
            Layout.CheckLoop(xy);
            return Enumerable.Range(0,xy.Length/2).Select(i=>new Vector2(xy[i*2],xy[i*2+1])*.0001f).ToArray();
        }
        internal static Vector2[] Round(bool arch,float width,float height)
        {
            float rise=arch?Mathf.Min(.5f*width/height,1):.5f;
            var path=new List<Vector2>();
            if(arch && rise<1) {path.Add(Vector2.zero);path.Add(Vector2.right);}
            for(int i=0;i<(arch?25:48);i++)
            {
                float a=i*Mathf.PI/24;
                path.Add(new Vector2(.5f+.5f*Mathf.Cos(a),1-rise+rise*Mathf.Sin(a)));
            }
            return path.ToArray();
        }
        internal static Vector2[] Contour(Cutout c)=>c.shape==Aperture.Polygon?Loop(c.path):
            Round(c.shape==Aperture.Arch,c.Width,c.Height);
        internal static Vector2[] Footprint(Block b)
        {
            if(b.form==Form.Polygon && (b.kind==Part.Floor || b.kind==Part.Ceiling || b.kind==Part.Wall))
                return Enumerable.Range(0,b.path.Length/2).Select(i=>new Vector2(
                    (b.path[2*i]-b.x0)/(float)(b.x1-b.x0),
                    (b.path[2*i+1]-b.z0)/(float)(b.z1-b.z0))).ToArray();
            if(b.form==Form.Polygon) return Loop(b.path);
            if(b.form==Form.Cylinder) return Round(false,1,1);
            if(b.form!=Form.Chamfer) return new[]{Vector2.zero,Vector2.right,Vector2.one,Vector2.up};
            float x=b.bevel/(float)(b.x1-b.x0),z=b.bevel/(float)(b.z1-b.z0);
            return new[]{new Vector2(x,0),new Vector2(1-x,0),new Vector2(1,z),new Vector2(1,1-z),
                new Vector2(1-x,1),new Vector2(x,1),new Vector2(0,1-z),new Vector2(0,z)};
        }
        public static Mesh Build(Block b,Cutout cut)
        {
            bool invert=b.kind==Part.Infill;
            int axis=invert?cut.axis:b.form==Form.Ramp?2:1;
            int u=axis==0?2:0,v=axis==1?2:1;
            Vector2[] loop=invert?Contour(cut):b.form==Form.Ramp?new[]{Vector2.zero,Vector2.right,Vector2.one}:Footprint(b);
            for(int i=0;i<loop.Length;i++)
                loop[i]=new Vector2(Mathf.Round(loop[i].x*100000)*.00001f,Mathf.Round(loop[i].y*100000)*.00001f);
            float signed=0;
            for(int i=0;i<loop.Length;i++)
            {
                var a=loop[i];var d=loop[(i+1)%loop.Length];signed+=a.x*d.y-a.y*d.x;
            }
            if(signed<0) Array.Reverse(loop);
            var vertices=new List<Vector3>();var uv=new List<Vector2>();var indices=new List<int>();
            var dir=Vector3.zero;dir[axis]=1;
            var scale=new Vector3(b.x1-b.x0,b.y1-b.y0,b.z1-b.z0)*.001f;
            Vector3 Map(Vector2 p,float z)
            {
                var a=Vector3.zero;a[axis]=z;a[u]=p.x-.5f;a[v]=p.y-.5f;return a;
            }
            void Tri(Vector3 a,Vector3 d,Vector3 e,Vector3 normal)
            {
                var n=Vector3.Cross(d-a,e-a);
                if(n.sqrMagnitude<1e-16f) return;
                if(Vector3.Dot(n,normal)<0) {var t=d;d=e;e=t;}
                int x=Mathf.Abs(n.y)>Mathf.Abs(n.x)?1:0;
                if(Mathf.Abs(n.z)>Mathf.Abs(n[x])) x=2;
                void Add(Vector3 pt)
                {
                    indices.Add(vertices.Count);vertices.Add(pt);
                    pt=Vector3.Scale(pt,scale);uv.Add(new Vector2(pt[x==0?2:0],pt[x==1?2:1]));
                }
                Add(a);Add(d);Add(e);
            }
            void Edge(Vector2 a,Vector2 d,bool reverse)
            {
                var normal=Vector3.zero;normal[u]=d.y-a.y;normal[v]=a.x-d.x;
                if(reverse) normal=-normal;
                var p=Map(a,-.5f);var q=Map(d,-.5f);
                Tri(p,q,q+dir,normal);Tri(p,q+dir,p+dir,normal);
            }
            // Slice only at contour vertices. Sorted crossings define strips
            // of a simple concave polygon, or its complement inside a cut.
            var lines=loop.Select(p=>p.x).Concat(new[]{0f,1f}).Distinct().OrderBy(t=>t).ToArray();
            for(int i=0;i<lines.Length-1;i++)
            {
                float l=lines[i],r=lines[i+1],mid=(l+r)*.5f;
                if(r-l<.000001f) continue;
                var rows=new List<Vector2>();
                if(invert){rows.Add(Vector2.zero);rows.Add(Vector2.one);}
                for(int j=0;j<loop.Length;j++)
                {
                    var a=loop[j];var d=loop[(j+1)%loop.Length];
                    if(mid<=Mathf.Min(a.x,d.x) || mid>=Mathf.Max(a.x,d.x)) continue;
                    float Y(float t)=>Mathf.Lerp(a.y,d.y,(t-a.x)/(d.x-a.x));
                    rows.Add(new Vector2(Y(l),Y(r)));
                }
                rows.Sort((a,d)=>(a.x+a.y).CompareTo(d.x+d.y));
                for(int j=0;j+1<rows.Count;j+=2)
                {
                    var lo=rows[j];var hi=rows[j+1];
                    if(hi.x+hi.y-lo.x-lo.y<.000001f) continue;
                    foreach(int k in new[]{-1,1})
                    {
                        float h=.5f*k;
                        var a=Map(new Vector2(l,lo.x),h);var d=Map(new Vector2(r,lo.y),h);
                        var e=Map(new Vector2(r,hi.y),h);var g=Map(new Vector2(l,hi.x),h);
                        Tri(a,d,e,dir*k);Tri(a,e,g,dir*k);
                    }
                    if(invert && lo==Vector2.zero) Edge(new Vector2(l,0),new Vector2(r,0),false);
                    if(invert && hi==Vector2.one) Edge(new Vector2(r,1),new Vector2(l,1),false);
                    if(invert && l==0) Edge(new Vector2(l,hi.x),new Vector2(l,lo.x),false);
                    if(invert && r==1) Edge(new Vector2(r,lo.y),new Vector2(r,hi.y),false);
                }
            }
            for(int i=0;i<loop.Length;i++)
            {
                var a=loop[i];var d=loop[(i+1)%loop.Length];
                if(invert && (a.x==d.x && (a.x==0 || a.x==1) || a.y==d.y && (a.y==0 || a.y==1))) continue;
                Edge(a,d,invert);
            }
            if(vertices.Count==0) throw new LayoutError("该轮廓覆盖整个方框，请使用矩形洞口。");
            var mesh=new Mesh{name="NaRoom profile "+b.source};
            mesh.SetVertices(vertices);mesh.SetUVs(0,uv);mesh.SetTriangles(indices,0);
            mesh.RecalculateNormals();mesh.RecalculateTangents();
            return mesh;
        }
    }
}
