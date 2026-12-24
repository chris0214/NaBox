using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace NaRoom
{
    internal sealed partial class FixtureMesh
    {
        // A linked roof belongs to the exposed part of this storey. Use the
        // upper room envelopes, never the slabs after punching the stair well.
        // Stop at wall centrelines so the cut edge is buried in the plaster.
        internal sealed class UpperStrip
        {
            internal readonly float left,right,front,back;
            readonly Vector2[] corners;
            internal UpperStrip(float l,float r,float a,float b,float c,float d)
            {
                left=l;right=r;front=Math.Min(a,b);back=Math.Max(c,d);
                corners=new[]{new Vector2(l,a),new Vector2(r,b),new Vector2(r,d),new Vector2(l,c)};
            }

            // Split a concave wall path only at changes of edge. This keeps
            // recesses and arcs, unlike subtracting the room's bounding box.
            internal static IEnumerable<UpperStrip> From(Room room)
            {
                if(!room.Profiled)
                {
                    yield return new UpperStrip(room.x0*.001f,room.x1*.001f,
                        room.z0*.001f,room.z0*.001f,room.z1*.001f,room.z1*.001f);
                    yield break;
                }
                var path=room.contour;
                var xs=Enumerable.Range(0,path.Length/2).Select(i=>path[2*i]).Distinct().OrderBy(x=>x).ToArray();
                var spans=new List<(float a,float b)>();
                for(int k=1;k<xs.Length;k++)
                {
                    int x0=xs[k-1],x1=xs[k];
                    spans.Clear();
                    for(int i=0;i<path.Length;i+=2)
                    {
                        int j=(i+2)%path.Length;
                        int a=path[i],b=path[j];
                        if(Math.Min(a,b)>x0 || Math.Max(a,b)<x1)continue;
                        float At(int x)=>(float)(path[i+1]+(path[j+1]-path[i+1])*((double)(x-a)/(b-a)))*.001f;
                        spans.Add((At(x0),At(x1)));
                    }
                    spans.Sort((a,b)=>(a.a+a.b).CompareTo(b.a+b.b));
                    for(int j=1;j<spans.Count;j+=2)
                        yield return new UpperStrip(x0*.001f,x1*.001f,spans[j-1].a,spans[j-1].b,spans[j].a,spans[j].b);
                }
            }

            double Side(Vector3 p,int edge)
            {
                var a=corners[edge];var b=corners[(edge+1)%4];
                return ((double)b.x-a.x)*(p.z-a.y)-((double)b.y-a.y)*(p.x-a.x);
            }

            internal List<RoofVertex> Subtract(List<RoofVertex> polygon,List<List<RoofVertex>> result)
            {
                int common=15;
                foreach(var v in polygon)
                {
                    var p=v.pos;
                    common&=(p.x<left?1:p.x>right?2:0) | (p.z<front?4:p.z>back?8:0);
                    if(common==0)break;
                }
                if(common!=0){result.Add(polygon);return null;}
                int start=result.Count;
                var piece=polygon;
                for(int i=0;i<4;i++)
                {
                    if(corners[i].Equals(corners[(i+1)%4]))continue;
                    bool positive=false,negative=false;
                    foreach(var v in piece)
                    {
                        double side=Side(v.pos,i);
                        positive|=side>0;negative|=side<0;
                    }
                    if(!negative)continue;
                    if(!positive)
                    {
                        // A separating plane means the original face is intact.
                        result.RemoveRange(start,result.Count-start);
                        result.Add(polygon);
                        return null;
                    }
                    var inside=new List<RoofVertex>(piece.Count+1);
                    var outside=new List<RoofVertex>(piece.Count+1);
                    var prev=piece[piece.Count-1];
                    double u=Side(prev.pos,i);
                    foreach(var v in piece)
                    {
                        double w=Side(v.pos,i);
                        if(u*w<0)
                        {
                            var cross=RoofVertex.Between(prev,v,u/(u-w));
                            inside.Add(cross);outside.Add(cross);
                        }
                        if(w>=0)inside.Add(v);
                        if(w<=0)outside.Add(v);
                        prev=v;u=w;
                    }
                    result.Add(outside);
                    piece=inside;
                }
                return piece;
            }
        }

        // Reuse the same clearance for all pieces and LODs of a fitted roof.
        // This context is local to a single rebuild. No dependency is saved
        // in the floor plan and the requested ridge heights remain editable.
        internal sealed class Setback
        {
            readonly Dictionary<int,float> factors=new Dictionary<int,float>();
            readonly List<(UpperStrip strip,float sill)> windows=new List<(UpperStrip,float)>();
            internal readonly List<UpperStrip> strips;

            internal Setback(Layout upper)
            {
                strips=upper.Floors.SelectMany(UpperStrip.From).ToList();
                foreach(var cut in upper.cuts)
                {
                    if(!cut.wall || cut.depth!=0 || cut.bottom<=0)continue;
                    var wall=upper.GetWall(cut.host);
                    if(!wall.Exterior)continue;
                    // Sweep the outside sill and its trim. Split oblique and
                    // curved openings to avoid sweeping their bounding boxes.
                    double reach=wall.minus!=0?190:-190;
                    int steps=wall.free?Math.Max(1,(cut.right-cut.left+119)/120):1;
                    double At(int i)=>cut.left-55+(cut.right-cut.left+110)*((double)i/steps);
                    for(int j=0;j<steps;j++)
                    {
                        var a=wall.OnWall(At(j));var b=wall.OnWall(At(j+1));
                        var c=wall.OnWall(At(j),reach);var d=wall.OnWall(At(j+1),reach);
                        float x=(float)Math.Min(Math.Min(a.x,b.x),Math.Min(c.x,d.x))*.001f;
                        float y=(float)Math.Max(Math.Max(a.x,b.x),Math.Max(c.x,d.x))*.001f;
                        float lo=(float)Math.Min(Math.Min(a.z,b.z),Math.Min(c.z,d.z))*.001f;
                        float hi=(float)Math.Max(Math.Max(a.z,b.z),Math.Max(c.z,d.z))*.001f;
                        windows.Add((new UpperStrip(x,y,lo,lo,hi,hi),(Layout.StoreyRise+cut.bottom-85)*.001f));
                    }
                }
            }

            // Test actual sloping triangles under each window, not just the
            // ridge height. One multiplier preserves valleys between unlike
            // pitches. Measure the detailed roof even for a collider preview.
            internal float Scale(Layout plan,Fixture roof,FixtureMesh current)
            {
                if(windows.Count==0)return 1;
                if(factors.TryGetValue(roof.id,out float factor))return factor;
                var group=plan.RoofGroup(roof);
                float seat=roof.elevation*.001f;
                float bearing=Layout.StoreyRise*.001f;
                factor=1;
                var polygon=new List<RoofVertex>(3);
                var outside=new List<List<RoofVertex>>();
                foreach(var part in group)
                {
                    var raw=current;
                    if(part.id!=roof.id || current==null)
                    {
                        var saved=plan.fixtures.Find(k=>k.id==part.id);
                        raw=new FixtureMesh(saved.id==0?part:saved);
                        raw.RoofAssembly(plan,false);
                    }
                    for(int j=0;j<raw.points.Count;j+=3)
                    {
                        var a=raw.points[j];var b=raw.points[j+1];var c=raw.points[j+2];
                        float top=Math.Max(a.y,Math.Max(b.y,c.y));
                        foreach(var window in windows)
                        {
                            if(top-seat<=window.sill-bearing)continue;
                            var s=window.strip;
                            if(a.x<s.left && b.x<s.left && c.x<s.left || a.x>s.right && b.x>s.right && c.x>s.right ||
                               a.z<s.front && b.z<s.front && c.z<s.front || a.z>s.back && b.z>s.back && c.z>s.back)continue;
                            polygon.Clear();outside.Clear();
                            polygon.Add(new RoofVertex(a));polygon.Add(new RoofVertex(b));polygon.Add(new RoofVertex(c));
                            var hit=s.Subtract(polygon,outside);
                            if(hit==null)continue;
                            foreach(var v in hit)
                                if(v.pos.y-seat>window.sill-bearing)
                                    factor=Math.Min(factor,Math.Max(.015f,window.sill-bearing)/(v.pos.y-seat));
                        }
                    }
                }
                foreach(var part in group)factors[part.id]=factor;
                return factor;
            }
        }

        internal static Setback Clearance(NaRoomDocument doc)
        {
            if(!doc || !doc.above)return null;
            // A wire preview may be the first operation after reloading a scene.
            if(string.IsNullOrEmpty(ModuleRoot))SceneBuilder.Palette(doc);
            return new Setback(doc.above.plan);
        }

        internal readonly struct RoofVertex
        {
            internal readonly Vector3 pos,normal;
            internal readonly Vector2 tex;
            internal RoofVertex(Vector3 point,Vector2 uv=default,Vector3 n=default){pos=point;tex=uv;normal=n;}
            internal static RoofVertex Between(RoofVertex a,RoofVertex b,double t)
            {
                float Mix(float x,float y)=>(float)(x*(1-t)+y*t);
                return new RoofVertex(new Vector3(Mix(a.pos.x,b.pos.x),Mix(a.pos.y,b.pos.y),Mix(a.pos.z,b.pos.z)),
                    Vector2.LerpUnclamped(a.tex,b.tex,(float)t),Vector3.LerpUnclamped(a.normal,b.normal,(float)t));
            }
        }

        // Clip before welding, while each face still has its own UVs, hard
        // edges and tile-slope identity. The same cut applies to both LODs,
        // the wire preview and the physical roof.
        void TrimUpper(Layout plan,Setback above,bool physical=false)
        {
            if(above==null || f.roofScope==0)return;
            var strips=above.strips;
            float scale=above.Scale(plan,f,physical || !Rich?null:this);
            float seat=f.elevation*.001f;
            Vector3 Fit(Vector3 p)
            {
                // The outer slab closure of a non-top storey rises to the
                // next finished floor. Keep the plate foot against the wall.
                float bearing=Layout.StoreyRise*.001f;
                if(p.y>=seat)p.y=bearing+(p.y-seat)*scale;
                else if(p.y>Layout.Height*.001f)
                    p.y+=(bearing-seat)*Mathf.InverseLerp(Layout.Height*.001f,seat,p.y);
                return p;
            }
            var pieces=new List<List<RoofVertex>>();
            var next=new List<List<RoofVertex>>();
            void Clip(List<RoofVertex> polygon)
            {
                pieces.Clear();pieces.Add(polygon);
                foreach(var strip in strips)
                {
                    next.Clear();
                    foreach(var piece in pieces)strip.Subtract(piece,next);
                    (pieces,next)=(next,pieces);
                    if(pieces.Count==0)break;
                }
            }
            var input=new List<RoofVertex>(3);
            if(wire!=null)
            {
                var edges=wire.ToArray();wire.Clear();
                for(int i=0;i<edges.Length;i+=2)
                {
                    input.Clear();
                    input.Add(new RoofVertex(Fit(edges[i])));
                    input.Add(new RoofVertex(Fit(edges[i+1])));
                    Clip(input);
                    foreach(var line in pieces)
                    {
                        var a=line[0].pos;
                        foreach(var b in line)if(a!=b.pos){Edge(a,b.pos);break;}
                    }
                }
                return;
            }

            var smooth=new Vector3[points.Count];
            if(polished!=null)
            {
                foreach(var pair in polished)smooth[pair.index]=pair.normal;
                polished.Clear();
            }
            var original=points.ToArray();var tex=uv.ToArray();
            points.Clear();uv.Clear();
            var ids=new int[original.Length];
            foreach(var pair in slopes)ids[pair.Key]=pair.Value+1;
            slopes.Clear();
            RoofVertex Read(int i)
            {
                var n=smooth[i];
                if(scale<1)n.y/=scale;
                return new RoofVertex(Fit(original[i]),tex[i],n);
            }
            foreach(var face in faces.ToArray())
            {
                var target=new List<int>(face.Value.Count);
                for(int i=0;i<face.Value.Count;i+=3)
                {
                    int j=face.Value[i];
                    input.Clear();input.Add(Read(j));input.Add(Read(j+1));input.Add(Read(j+2));
                    Clip(input);
                    void Emit(RoofVertex v)
                    {
                        int index=points.Count;
                        if(ids[j]!=0)slopes[index]=ids[j]-1;
                        if(polished!=null && v.normal.sqrMagnitude>1e-8f)polished.Add((index,v.normal.normalized));
                        target.Add(index);points.Add(v.pos);uv.Add(v.tex);
                    }
                    foreach(var piece in pieces)
                    for(int k=2;k<piece.Count;k++)
                    {
                        var a=piece[0];var b=piece[k-1];var c=piece[k];
                        if(Vector3.Cross(b.pos-a.pos,c.pos-a.pos).sqrMagnitude<1e-15f)continue;
                        Emit(a);Emit(b);Emit(c);
                    }
                }
                if(target.Count==0)faces.Remove(face.Key);else faces[face.Key]=target;
            }
        }
    }
}
