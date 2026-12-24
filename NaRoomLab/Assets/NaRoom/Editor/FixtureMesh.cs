using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace NaRoom
{
    // One hard-edged mesh per editable component, with a second, simpler mesh
    // for walking on stairs. All positions are in diagram (world) coordinates.
    internal sealed partial class FixtureMesh
    {
        const int Wood=5, Dark=6, Trim=7, Glass=8, Tile=9, Brass=10;
        static readonly Vector3 Up=Vector3.up;
        readonly List<Vector3> points=new List<Vector3>();
        readonly List<Vector2> uv=new List<Vector2>();
        readonly Dictionary<int,List<int>> faces=new Dictionary<int,List<int>>();
        readonly Fixture f;
        readonly List<Vector3> wire;
        Vector3[] lines;
        readonly Vector3 start,finish;
        public bool Empty=>points.Count==0;
        public bool Solid=>f.kind!=FixtureKind.Skirt;
        public FixtureMesh ramp;
        public IEnumerable<int> Slots=>faces.Keys;

        FixtureMesh(Fixture item,bool preview=false)
        {
            if(preview) wire=new List<Vector3>();
            f=item;
            start=new Vector3(f.x,f.elevation,f.z)*.001f;
            finish=new Vector3(f.endX,f.elevation,f.endZ)*.001f;
        }
        public static FixtureMesh Build(Layout p,Fixture f,bool preview=false,Setback above=null)
        {
            var m=new FixtureMesh(f,preview);
            m.joinery=m.Rich && (f.Frame || f.kind==FixtureKind.Skirt);
            switch(f.kind)
            {
                case FixtureKind.Door:
                case FixtureKind.Window:
                    var port=p.PortalAt(f.anchor);
                    if(f.Dressed) m.StyledPortal(port,false);
                    else m.Frame(port,p);
                    m.FollowOpening(port);
                    break;
                case FixtureKind.Skirt: m.StyledSkirt(p);break;
                case FixtureKind.Column: if(f.Dressed) m.StyledColumn(false); else m.Column();break;
                case FixtureKind.Beam:
                    if(f.Dressed) m.StyledBeam(p);
                    else { m.Beam();if(m.Rich) m.KneeBraces(p,f.width*.001f,f.height*.001f); }
                    break;
                case FixtureKind.Roof: m.RoofAssembly(p,false);m.TrimUpper(p,above);break;
                case FixtureKind.Stairs: m.Staircase();break;
            }
            return m;
        }
        internal static FixtureMesh Physical(Layout p,Fixture f,Setback above=null)
        {
            var m=new FixtureMesh(f);
            if(f.Frame) {var port=p.PortalAt(f.anchor);m.StyledPortal(port,true);m.FollowOpening(port);}
            else if(f.kind==FixtureKind.Roof) {m.RoofAssembly(p,true);m.TrimUpper(p,above,true);}
            else if(f.kind==FixtureKind.Beam) m.Beam();
            else m.StyledColumn(true);
            return m;
        }

        public Mesh Bake(string name)
        {
            var m=new Mesh{name=name};
            if(points.Count>65534) m.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;
            if(tileBatch) return BakeTiles(m);
            m.SetVertices(points);
            m.SetUVs(0,uv);
            m.subMeshCount=faces.Count;
            int index=0;
            foreach(var indices in faces.Values) m.SetTriangles(indices,index++,false);
            m.RecalculateBounds(); m.RecalculateNormals();
            if(imported.Count!=0)
            {
                var normals=m.normals;
                foreach(var part in imported) part.normals.CopyTo(normals,part.start);
                m.normals=normals;
            }
            if(polished!=null)
            {
                var normals=m.normals;
                foreach(var pair in polished)normals[pair.index]=pair.normal;
                m.normals=normals;
            }
            if(joinery || contourSurface)m.RecalculateTangents();
            if(joinery)CompactJoinery(m);
            return m;
        }

        public void Outline(Color tint)
        {
            UnityEditor.Handles.color=tint;
            if(wire==null || wire.Count==0) return;
            if(lines==null) lines=wire.ToArray();
            UnityEditor.Handles.DrawLines(lines);
        }

        void Edge(Vector3 a,Vector3 b)
        {
            wire.Add(a);wire.Add(b);
        }

        void Tri(Vector3 a,Vector3 b,Vector3 c,Vector3 inside,int mat)
        {
            if(wire!=null) {Edge(a,b);Edge(b,c);Edge(c,a);return;}
            var n=Vector3.Cross(b-a,c-a);
            if(n.sqrMagnitude<1e-15f) return;
            if(Vector3.Dot(n,a-inside)<0) (b,c)=(c,b);
            int tone=tileBatch && mat<FasciaAtlas && mat!=PanGrey && mat!=PanSilver?RoofTone(mat):-1;
            if(tone>=0) mat=FasciaAtlas;
            if(joinery)mat=SurfaceSlot(mat);
            if(!faces.TryGetValue(mat,out var list)) faces.Add(mat,list=new List<int>());
            int i=points.Count;
            var tangent=Mathf.Abs(n.normalized.y)>.85f?Vector3.right:Vector3.Cross(n.normalized,Up).normalized;
            var bitangent=Vector3.Cross(n.normalized,tangent);
            if(joinery)
            {
                // The V axis of Oak Veneer follows its fibres. Project the board's
                // length onto this face, including mitres and sloping profiles.
                var face=n.normalized;
                var axis=Vector3.ProjectOnPlane(grain,face);
                if(axis.sqrMagnitude<.001f)axis=Vector3.ProjectOnPlane(Mathf.Abs(face.y)>.9f?Vector3.forward:Up,face);
                bitangent=axis.normalized;
                tangent=Vector3.Cross(bitangent,face);
                if(mat==MillBrass || mat==MillGraphite) (tangent,bitangent)=(bitangent,tangent*5);
                else {tangent*=.79f;bitangent*=.58f;}
            }
            void Vertex(Vector3 p)
            {
                points.Add(p);
                if(tone>=0) uv.Add(new Vector2(((tone%8)+.5f)/8,((tone/8)+.5f)/4));
                else
                {
                    if(joinery)p-=basis;
                    uv.Add(new Vector2(Vector3.Dot(p,tangent),Vector3.Dot(p,bitangent))+(joinery?phase:Vector2.zero));
                }
            }
            Vertex(a);Vertex(b);Vertex(c);
            list.Add(i);list.Add(i+1);list.Add(i+2);
        }
        void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Vector3 center,int mat)
        {
            if(wire!=null) {Edge(a,b);Edge(b,c);Edge(c,d);Edge(d,a);return;}
            Tri(a,b,c,center,mat); Tri(c,d,a,center,mat);
        }
        // Four ordered top corners, four corresponding bottom corners.
        void Prism(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Vector3 e,Vector3 g,Vector3 h,Vector3 j,int mat,int cap=-1)
        {
            if(wire!=null)
            {
                Edge(a,b);Edge(b,c);Edge(c,d);Edge(d,a);
                Edge(e,g);Edge(g,h);Edge(h,j);Edge(j,e);
                Edge(a,e);Edge(b,g);Edge(c,h);Edge(d,j);
                return;
            }
            Vector3 mid=(a+b+c+d+e+g+h+j)/8f;
            Quad(a,b,c,d,mid,cap<0?mat:cap);Quad(e,g,h,j,mid,mat);
            Quad(a,b,g,e,mid,mat);Quad(b,c,h,g,mid,mat);
            Quad(c,d,j,h,mid,mat);Quad(d,a,e,j,mid,mat);
        }
        void Slab(Vector3 a,Vector3 b,Vector3 c,Vector3 d,float thickness,int mat)
        {
            var y=Up*thickness;
            Prism(a,b,c,d,a-y,b-y,c-y,d-y,mat);
        }
        void Box(Vector3 center,Vector3 x,Vector3 y,Vector3 z,int mat)
        {
            if(joinery)
            {
                var axis=x.sqrMagnitude>y.sqrMagnitude?x:y;
                Grain(z.sqrMagnitude>axis.sqrMagnitude?z:axis,center);
            }
            x*=.5f; y*=.5f; z*=.5f;
            var a=center+y-x-z;var b=a+2*x;var c=b+2*z;var d=c-2*x;
            Prism(a,b,c,d,a-2*y,b-2*y,c-2*y,d-2*y,mat);
        }
        void Bar(Vector3 a,Vector3 b,float width,float height,int mat)
        {
            var along=b-a;
            var side=Vector3.Cross(Up,along).normalized;
            if(side.sqrMagnitude<.1f) side=Vector3.right;
            Box((a+b)/2,side*width,Vector3.Cross(along.normalized,side)*height,along,mat);
        }
        void Tube(Vector3 a,Vector3 b,float r,int mat,int sides=10)
        {
            if(wire!=null && r<.05f) {Edge(a,b);return;}
            var n=(b-a).normalized;
            var x=Vector3.Cross(n,Mathf.Abs(n.y)>.9f?Vector3.forward:Up).normalized*r;
            var y=Vector3.Cross(n,x);
            var mid=(a+b)/2;
            Vector3 At(int i)=>x*Mathf.Cos(i*2*Mathf.PI/sides)+y*Mathf.Sin(i*2*Mathf.PI/sides);
            for(int i=0;i<sides;i++)
            {
                var u=At(i);var v=At(i+1);
                if(wire!=null)
                {
                    Edge(a+u,a+v);Edge(b+u,b+v);
                    if(i%(sides/4)==0) Edge(a+u,b+u);
                    continue;
                }
                Quad(a+u,a+v,b+v,b+u,mid,mat);
                Tri(a,a+u,a+v,mid,mat);Tri(b,b+u,b+v,mid,mat);
            }
        }

        void Column()
        {
            float h=f.height*.001f,w=f.width*.001f;
            void Section(float offset,float length,float diameter,int mat)
            {
                var a=start+Up*offset;
                if(f.style==1) Tube(a,a+Up*length,diameter*.5f,mat,28);
                else Box(a+Up*(length/2),Vector3.right*diameter,Up*length,Vector3.forward*diameter,mat);
            }
            float cap=f.detail?Mathf.Min(w*.28f,h*.12f):0;
            Section(cap,h-2*cap,w,f.style==2?Dark:Trim);
            if(f.detail)
            {
                if(Rich && f.style!=1)
                {
                    var dx=Vector3.right*w*1.32f;var dz=Vector3.forward*w*1.32f;
                    Stamp("Crown",start+Up*cap,dx,dz,-Up*(cap/.33f),Dark);
                    Stamp("Crown",start+Up*(h-cap),dx,dz,Up*(cap/.33f),Dark);
                }
                else
                {
                    Section(0,cap,w*1.28f,Dark);
                    Section(h-cap,cap,w*1.28f,Dark);
                    if(Rich)
                    {
                        Section(cap*.5f,cap*.28f,w*1.4f,Brass);
                        Section(h-cap*.78f,cap*.28f,w*1.4f,Brass);
                    }
                }
                if(Rich && f.style!=1)
                {
                    foreach(float sign in new[]{-1f,1f})
                    {
                        var mid=start+Up*h*.5f;
                        var edge=Vector3.right*(sign*w*.415f);
                        foreach(float side in new[]{-1f,1f})
                        {
                            var center=mid+edge+Vector3.forward*(side*w*.5f);
                            Box(center,Vector3.right*w*.075f,Up*(h-2.5f*cap),Vector3.forward*.012f,Wood);
                            Box(mid+new Vector3(side*w*.5f,0,edge.x),Vector3.right*.012f,Up*(h-2.5f*cap),Vector3.forward*w*.075f,Wood);
                        }
                    }
                }
                Section(cap,cap*.25f,w*1.09f,Brass);
                Section(h-cap*1.25f,cap*.25f,w*1.09f,Brass);
            }
        }
        void Beam()
        {
            float h=f.height*.001f,w=f.width*.001f;
            var offset=Up*h*.5f;
            Bar(start+offset,finish+offset,w,h,f.style==0?Wood:Dark);
            if(f.style==1)
            {
                Bar(start+Up*h,finish+Up*h,w*1.3f,h*.13f,Trim);
                Bar(start,finish,w*1.3f,h*.13f,Trim);
            }
        }
        void Frame(Portal a,Layout layout)
        {
            Vector3 across=a.vertical?Vector3.forward:Vector3.right;
            Vector3 normal=(a.vertical?Vector3.right:Vector3.forward)*(f.reverse?-1:1);
            var origin=(a.vertical?Vector3.right:Vector3.forward)*(a.line*.001f)+across*(a.left*.001f)+Up*(a.bottom*.001f);
            float w=(a.right-a.left)*.001f,h=(a.top-a.bottom)*.001f;
            float jamb=Mathf.Min(f.width*.001f,Mathf.Min(w,h)*.18f);
            float depth=a.thickness*.001f+.042f;
            void Panel(float x,float y,float z,float width,float height,float t,int mat)
                =>Box(origin+across*x+Up*y+normal*z,across*width,Up*height,normal*t,mat);
            if(f.kind==FixtureKind.Door)
            {
                var panel=new Panel(this,origin+across*w*.5f,across,normal);
                if(Rich)Moulding(panel,w,h,jamb,depth,true,Cedar,Nut);
                else foreach(float sign in new[]{-1f,1f})
                {
                    float z=sign*(depth-.02f)*.5f;
                    foreach(float x in new[]{-jamb/2,w+jamb/2}) Panel(x,h/2,z,jamb,h,.02f,Wood);
                    Panel(w/2,h+jamb/2,z,w+2*jamb,jamb,.02f,Wood);
                }
                if(f.style==0 || openingFrame) return;
                float leaf=f.style==2?w/2:w;
                for(int i=0;i<(f.style==2?2:1);i++)
                {
                    float x=i==0?-.024f:w+.024f;
                    if(Rich && leaf>.26f && h>.52f)
                    {
                        HingePins(panel,i==0?-1:1,w,h,depth,Brass);
                        var face=new Panel(this,origin+across*x+Up*.014f+normal*(depth/2+leaf/2),normal,across);
                        OakLeaf(face,leaf-.006f,h-.028f);
                    }
                    else
                    {
                        Panel(x,h/2,depth/2+leaf/2,.045f,h-.028f,leaf,Wood);
                        Panel(x,h*.48f,depth/2+leaf*.87f,.12f,.05f,.05f,Brass);
                        foreach(float y in new[]{h*.23f,h*.75f})
                            Panel(x,y,depth/2+leaf/2,.054f,h*.38f,leaf*.78f,Dark);
                    }
                }
                return;
            }
            var frame=new Panel(this,origin+across*w*.5f,across,normal);
            if(Rich)Moulding(frame,w,h,jamb,depth,false,Dark,Black);
            else frame.Rim(0,h/2,w,h,jamb,depth,Dark);
            if(openingFrame)return;
            float innerW=w-2*jamb,innerH=h-2*jamb;
            float bar=Mathf.Min(.034f,innerW/f.count*.22f,innerH/f.rows*.22f);
            bool pair=Rich && f.count==2 && f.style==1 && innerW>.54f && innerH>.47f;
            for(int i=1;i<f.count;i++)
            {
                if(!pair)Panel(jamb+innerW*i/f.count,h/2,0,bar,innerH,depth*.52f,Dark);
                else
                {
                    // Two meeting stiles with a narrow recessed gasket. The
                    // handle is on the active stile, never over the joint.
                    foreach(int s in Signs)
                        frame.Block(s*.019f,h/2,.035f,innerH,.111f,Dark);
                    frame.Block(0,h/2,.003f,innerH,.091f,Black);
                }
            }
            for(int j=1;j<f.rows;j++) Panel(w/2,jamb+innerH*j/f.rows,0,innerW,bar,depth*.54f,Dark);
            if(f.detail)
            {
                if(Rich)Glazing(frame,innerW,innerH,jamb);
                else Panel(w/2,h/2,0,innerW,innerH,.012f,Glass);
            }
            if(Rich && innerW>.18f && innerH>.18f)
            {
                // Recessed rubber seal and the retaining bead. The fixed and
                // full-height glazing have no handles in the middle of a pane.
                Bead(frame,innerW,innerH,jamb);
                if(f.detail && pair)
                {
                    var host=a.path.free?a.path:layout.walls.Find(v=>v.vertical==a.vertical && v.line==a.line && v.a<=a.left && v.b>=a.right);
                    int side=host.plus==0 && host.minus!=0?-1:1;
                    Latch(new Panel(this,frame.At(.019f,0),across,normal),h/2,side*(f.reverse?-1:1));
                }
            }
            if(a.bottom>80)
            {
                if(Rich)Stool(frame,w*.5f+.055f,depth,Trim);
                else Panel(w/2,-.023f,0,w+.11f,.046f,depth+.13f,Trim);
            }
        }
    }
}
