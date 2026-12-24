"""Blender 4.3 -b --factory-startup --disable-autoexec --python Modeling/BuildFurniture.py.
Only the active empty batch session is used. Models are in metres, front = -Y.
"""
from pathlib import Path
import bpy, math, struct, json, shutil
from mathutils import Vector, Matrix
from math import pi, sin, cos
root=Path(__file__).resolve().parent
src=root/'Furniture'
out=root.parent/'.checks/Furnishing/Bake'
out.mkdir(parents=True,exist_ok=True)
assets=out.parent/'NaRoomLab/Assets/NaRoom/Furniture/Textures'
assets.mkdir(exist_ok=True,parents=True)
for image in (src/'textures').glob('*.jpg'):
    shutil.copyfile(image,assets/image.name)
manifest=[]
def start():
    bpy.ops.wm.read_factory_settings(use_empty=True)

def put(o,mat):
    o.data.materials.append(bpy.data.materials.get(mat) or bpy.data.materials.new(mat))
    return o

def cube(x,y,z,w,d,h,m='Walnut',r=0,rot=0,segments=1):
    bpy.ops.mesh.primitive_cube_add(size=1,location=(x,y,z))
    o=put(bpy.context.object,m)
    o.data.transform(Matrix.Diagonal((w,d,h,1)))
    o.rotation_euler.z=rot
    if r:
        b=o.modifiers.new('round','BEVEL')
        b.width=min(r,min(w,d,h)*.47);b.segments=segments;b.harden_normals=True
        n=o.modifiers.new('flat','WEIGHTED_NORMAL');n.keep_sharp=True
    return o

def rod(a,b,r,m='Walnut',top=None,n=10):
    a,b=Vector(a),Vector(b)
    bpy.ops.mesh.primitive_cone_add(vertices=n,radius1=r,radius2=r if top==None else top,
        depth=(b-a).length,location=(a+b)*.5)
    o=put(bpy.context.object,m)
    o.rotation_euler=(b-a).to_track_quat('Z','Y').to_euler()
    for p in o.data.polygons: p.use_smooth=len(p.vertices)==4
    return o

def turn(x,y,z,profile,m,n=16):
    # Revolve a radius-height cross section. Caps are part of the same mesh.
    v=[(x+r*cos(a*2*pi/n),y+r*sin(a*2*pi/n),z+h) for r,h in profile for a in range(n)]
    f=[tuple(range(n-1,-1,-1))]
    for i in range(len(profile)-1):
        for j in range(n):
            k=i*n+j;t=i*n+(j+1)%n;f.append((k,t,t+n,k+n))
    f.append(tuple(range(len(v)-n,len(v))))
    data=bpy.data.meshes.new(m);data.from_pydata(v,[],f);data.update()
    for p in data.polygons: p.use_smooth=len(p.vertices)==4
    ob=bpy.data.objects.new(m,data);bpy.context.collection.objects.link(ob);return put(ob,m)

def bake(key,title,style,kind,fit=0,imported=False):
    ctx=bpy.context;ctx.view_layer.update()
    dg=ctx.evaluated_depsgraph_get()
    data={};pts=[]
    for obj in ctx.scene.objects:
        if obj.type!='MESH': continue
        o=obj.evaluated_get(dg);mesh=o.data;mesh.calc_loop_triangles()
        trans=o.matrix_world;normal=trans.to_3x3().inverted().transposed()
        for tri in mesh.loop_triangles:
            mat=mesh.materials[tri.material_index].name
            if key=='tatami':mat='Straw' if mat=='straw' else 'Indigo'
            elif imported:
                mat=key+('_legs' if 'leg' in mat.lower() else '_pillow') if key=='modern_arm_chair_01' else key
            sub=data.setdefault(mat,[])
            for l in reversed(tri.loops):
                p=trans@mesh.vertices[mesh.loops[l].vertex_index].co
                n=(normal@mesh.corner_normals[l].vector).normalized()
                if imported and key!='tatami':u,v=mesh.uv_layers.active.data[l].uv
                else:
                    ax=max(range(3),key=lambda a:abs(n[a]))
                    u,v=(p.y if ax==0 else p.x),(p.y if ax==2 else p.z)
                    if mat=='Straw':u*=1.4;v*=7
                sub.append((p,n,u,v));pts.append(p)
    minimum,maximum=[Vector(fn(p[i] for p in pts) for i in range(3)) for fn in (min,max)]
    center=(minimum+maximum)*.5;center.z=minimum.z
    dim=maximum-minimum;scale=fit/dim.z if fit else 1
    with (out/(key+'.bin')).open('wb') as file:
        for sub in data.values():
            file.write(struct.pack('<i',len(sub)))
            for p,n,u,v in sub:
                x,y,z=(p-center)*scale
                file.write(struct.pack('<8f',x,z,y,n.x,n.z,n.y,u,v))
    info=dict(key=key,title=title,style=style,kind=kind,materials=list(data),triangles=len(pts)//3,
              size=[round(dim[i]*scale,3) for i in (0,2,1)],source='CC0' if imported else 'NaRoom')
    print('ART',key,info['triangles'],info['size'],list(data));manifest.append(info)
    assert info['triangles']<=(8200 if key in seating else 3200),key

# Preserve baked fabric detail on these game meshes. Use the existing material
# layout so the seat and wooden trim of each model render in one submesh.
seating={'Sofa_01':'奶油布艺双人沙发','sofa_02':'拉扣皮革双人沙发','sofa_03':'雕花织锦三人沙发',
         'mid_century_lounge_chair':'曲木皮革休闲椅','painted_wooden_sofa':'灰蓝木框长椅'}
for key,title in seating.items():
    start()
    bpy.ops.import_scene.gltf(filepath=str(src/'Seating'/(key+'_2k.gltf')),import_pack_images=False)
    for image in (src/'Seating'/'textures').glob(key+'_*_2k.jpg'):
        if '_nor_gl_' in image.name or '_diff_' in image.name:
            shutil.copyfile(image,assets/image.name)
    fit={'sofa_03':.98,'painted_wooden_sofa':.96,'mid_century_lounge_chair':1.02}.get(key,0)
    bake(key,title,2,0,fit,imported=True)

for key,name,style,kind,height in [
    ('chinese_armchair','官帽椅',0,0,1.19),('chinese_sofa','长榻',0,0,0),
    ('chinese_tea_table','雕花茶几',0,1,0),('chinese_stool','方凳',0,0,.46),
    ('tatami','包边榻榻米',1,4,0),
    ('modern_arm_chair_01','布艺扶手椅',2,0,0),('painted_wooden_bench','木长椅',2,0,0),
    ('painted_wooden_cabinet_02','彩绘高柜',2,2,2.03),('painted_wooden_shelves','壁架',2,2,0)]:
    start()
    path=src/('tatami.glb' if key=='tatami' else key+'_1k.gltf')
    if key!='tatami':
        # Only geometry and slot names are needed. Unity loads the two jpg maps.
        import base64
        desc=json.loads(path.read_text())
        desc['materials']=[{'name':a['name']} for a in desc['materials']]
        for part in ['images','textures','samplers']:desc.pop(part,None)
        for buf in desc['buffers']:
            buf['uri']='data:application/octet-stream;base64,'+base64.b64encode((src/buf['uri']).read_bytes()).decode()
        path=out/(key+'.gltf')
        path.write_text(json.dumps(desc))
    bpy.ops.import_scene.gltf(filepath=str(path),import_pack_images=False)
    for o in bpy.context.scene.objects:
        if o.type!='MESH':continue
        if key=='modern_arm_chair_01':
            mod=o.modifiers.new('silhouette','DECIMATE');mod.ratio=.301;mod.use_collapse_triangulate=True
    bake(key,name,style,kind,height,True)

S=(-1,1)
def corners(x,y):
    return [(i*x,j*y) for i in S for j in S]
def lamp(w,h):
    for z in [.055,h-.055]:
        cube(0,0,z,w+.035,w+.035,.045,'Ink',.007)
        cube(0,0,z+.023,w+.012,w+.012,.008,'Gilt')
    cube(0,0,h/2,w-.023,w-.023,h-.10,'Washi',.009)
    for x,y in corners(w/2-.008,w/2-.008): cube(x,y,h/2,.024,.024,h,'Cypress',.004)
    for i in range(1,7):
        z=.06+(h-.12)*i/7
        for s in S:
            cube(0,s*(w/2-.007),z,w-.036,.009,.012,'Cypress')
            cube(s*(w/2-.007),0,z,.009,w-.036,.012,'Cypress')
start();lamp(.32,.91);bake('andon','行灯',1,3)
start()
for s in S:
    cube(.48*s,0,.15,.075,.51,.27,'Ink',.018)
    cube(.48*s,0,.032,.12,.58,.044,'Cypress',.01)
cube(0,0,.164,1,.065,.07,'Cypress',.008)
cube(0,0,.298,1.28,.72,.06,'Ink',.024,segments=2)
cube(0,0,.333,1.215,.654,.017,'Cypress',.008)
bake('chabudai','矮茶桌',1,1)
start()
cube(0,0,.035,.48,.53,.07,'Cypress',.028,segments=2)
cube(0,-.028,.107,.45,.426,.114,'Indigo',.055,segments=3)
for s in S:
    rod((s*.20,.20,.04),(s*.228,.277,.49),.027,'Cypress')
    cube(s*.183,.245,.303,.032,.043,.31,'Cypress',.009).rotation_euler.x=-.156
for z in [.192,.466]:cube(0,.201+z*.154,z,.45,.048,.064,'Cypress',.016)
cube(0,.235,.325,.31,.077,.229,'Indigo',.038,segments=2).rotation_euler.x=-.156
bake('zaisu','和室座椅',1,0)
start()
cube(0,0,.068,.62,.62,.13,'Moss',.06,segments=4)
cube(0,0,.066,.624,.624,.009,'Straw',.004)
for x,y in corners(.2,.2):rod((x,y,.129),(x,y,.135),.015,'Straw',n=8)
bake('zabuton','绗缝座垫',1,0)
start()
for i in range(4):
    x=(i-1.5)*.46
    cube(x,0,.048,.46,.508,.096,'Ink',.008)
    for j in range(i+1):
        z=.1+.26*(j+.5)
        cube(x,0,z,.46,.49,.26,'Walnut',.008)
        cube(x,-.25,z,.42,.024,.216,'Cypress',.009)
        cube(x,-.268,z,.135,.014,.06,'Ink',.006)
        rod((x-.052,-.291,z),(x+.052,-.291,z),.011,'Brass',n=8)
        for s in S:rod((x+s*.048,-.265,z),(x+s*.048,-.29,z),.009,'Ink',n=6)
    cube(x,0,.115+.26*(i+1),.46,.53,.03,'Ink',.006)
bake('kaidan','阶梯箪笥',1,2)
def screen(east):
    h=1.71;w=.547
    for i in range(3):
        a=.29*(-1)**i
        def slat(u,z,b,t,d,m,off=0):
            cube((i-1)*w*cos(a)+u*cos(a)-off*sin(a),u*sin(a)+off*cos(a),z,b,d,t,m,0,a)
        m='Walnut' if east else 'Cypress'
        for s in S:slat(s*(w/2-.019),h/2,.038,h,.055,m)
        slat(0,.18,w-.076,.23,.037,m)
        for z in [.32,h-.023]:slat(0,z,w-.076,.046,.054,m)
        slat(0,.994,w-.078,1.301,.009,'Straw' if east else 'RicePaper')
        for z in ([.44,.56,1.43,1.55] if east else [.56,.78,1,1.22,1.44]):slat(0,z,w-.077,.014,.022,m)
        for x in ([-.17,.17] if east else [-.118,0,.118]):slat(x,.994,.013,1.30,.02,m)
        if east:
            for y in [-.012,.012]:
                for j in range(12):
                    t=j*pi/6
                    def pt(q):return ((i-1)*w*cos(a)+.146*cos(q)*cos(a)-y*sin(a),.146*cos(q)*sin(a)+y*cos(a),1.01+.146*sin(q))
                    rod(pt(t),pt(t+pi/6),.01,'Brass',n=6)
start();screen(False);bake('byobu','障子折屏',1,4)
start();screen(True);bake('screen','月影围屏',0,4)

start()
# Moon shelf: joined octagonal rails, staggered shelves and vertical dividers.
for y in [-.163,.163]:
    def at(a):return (.8*cos(a),y,1.005+.8*sin(a))
    for i in range(32):rod(at(i*pi/16),at((i+1)*pi/16),.038,'Walnut',n=8)
for dz in [-.53,-.18,.18,.53]:
    x=math.sqrt(.8**2-dz**2)
    cube(0,0,1.005+dz,x*2,.336,.033,'Walnut',.004)
    cube(0,-.17,1.005+dz,x*2,.009,.007,'Gilt')
for s in S:
    cube(s*.435,0,.18,.095,.294,.36,'Walnut',.012)
    cube(s*.435,0,.035,.266,.458,.07,'Walnut',.012)
    cube(s*.21,0,1.005+s*.35,.032,.326,.327,'Walnut')
    cube(s*.363,0,1.005,.028,.326,.327,'Walnut')
    cube(s*.42,0,.231,.26,.345,.054,'Walnut')
cube(0,0,.147,1.08,.38,.088,'Walnut',.009)
bake('moon','月洞博古架',0,2)
start()
for x,y in corners(.72,.29):
    cube(x,y,.37,.069,.069,.74,'Walnut',.006)
    cube(x,y,.052,.075,.075,.038,'Brass')
for s in S:
    cube(0,s*.29,.664,1.38,.052,.108,'Walnut',.007)
    cube(s*.72,0,.667,.05,.536,.102,'Walnut',.005)
    cube(s*.72,0,.18,.04,.53,.035,'Walnut',.004)
    for x in [-.476,0,.476]:
        cube(x,s*.32,.664,.428,.022,.074,'Walnut',.006)
        rod((x,s*.328,.664),(x,s*.351,.664),.017,'Brass',n=10)
cube(0,0,.747,1.67,.757,.065,'Walnut',.013)
cube(0,0,.782,1.66,.746,.01,'Brass')
cube(0,0,.809,1.72,.792,.047,'Walnut',.01)
for s in S:cube(s*.84,0,.85,.039,.79,.066,'Walnut',.009)
bake('writing','翘头书案',0,1)
start()
cube(0,0,.016,.47,.302,.032,'Walnut',.009)
for s in S:
    cube(0,s*.147,.042,.47,.013,.021,'Walnut')
    cube(s*.229,0,.042,.012,.281,.021,'Walnut')
turn(0,.035,.032,[(.05,0),(.085,.05),(.074,.093),(.054,.106),(.058,.114),(.02,.13),(.015,.147)],'Porcelain')
rod((.063,.035,.081),(.141,.035,.152),.026,'Porcelain',.012)
for i in range(6):
    def q(k):return (-.071-.052*sin(k*pi/6),.035,.104+.046*cos(k*pi/6))
    rod(q(i),q(i+1),.009,'Porcelain',n=7)
for x,y in corners(.162,.086):
    turn(x,y,.032,[(.024,0),(.036,.018),(.04,.05),(.035,.05),(.026,.019)],'Porcelain',12)
    rod((x,y,.073),(x,y,.076),.034,'Tea',n=12)
bake('tea','白瓷茶盘',0,3)
start()
turn(0,0,0,[(.125,0),(.129,.038),(.082,.073),(.064,.102),(.054,.168),(.067,.243),(.119,.284)],'Walnut')
turn(0,0,.276,[(.1,0),(.127,.044),(.142,.148),(.127,.25),(.10,.294)],'Silk',12)
for j in range(12):
    a=j*pi/6
    for lo,hi in zip([(.10,0),(.127,.044),(.142,.148),(.127,.25)],[ (.127,.044),(.142,.148),(.127,.25),(.1,.294)]):
        rod((lo[0]*cos(a),lo[0]*sin(a),.276+lo[1]),(hi[0]*cos(a),hi[0]*sin(a),.276+hi[1]),.004,'Walnut',n=5)
turn(0,0,.568,[(.109,0),(.108,.017),(.05,.036),(.027,.059),(.026,.07)],'Walnut')
for z in [.049,.256,.578]:rod((0,0,z),(0,0,z+.012),.115,'Brass')
bake('silk','宫纱台灯',0,3)
start()
for x,y in corners(.78,.335):rod((x,y,0),(x*.95,y,.206),.024,'Brass',.044)
cube(0,0,.213,1.975,.84,.175,'OceanVelvet',.068,segments=2)
cube(0,.356,.553,1.928,.18,.682,'OceanVelvet',.087,segments=3)
for s in S:
    cube(.901*s,-.01,.438,.184,.874,.433,'OceanVelvet',.082,segments=3)
    cube(.902*s,-.01,.202,.186,.872,.022,'Brass',.01)
    cube(s*.4,-.091,.383,.789,.696,.172,'OceanVelvet',.08,segments=3)
    cube(s*.4,.18,.653,.788,.201,.49,'OceanVelvet',.096,segments=3).rotation_euler.x=-.13
    cube(s*.641,-.059,.614,.316,.182,.325,'Saffron',.088,s*.27,3).rotation_euler.y=s*.29
bake('sofa','丝绒双人沙发',2,0)
start()
turn(0,0,0,[(.331,0),(.333,.045),(.29,.068),(.25,.09),(.123,.139),(.091,.19),(.108,.24),(.092,.29),(.059,.54),(.08,.585),(.164,.635),(.188,.673)],'Walnut',24)
for radius,z in [(.332,.045),(.11,.236),(.094,.292),(.188,.675),(.573,.704)]:
    rod((0,0,z),(0,0,z+.011),radius,'Brass',n=24)
turn(0,0,.68,[(.566,0),(.572,.018),(.572,.038),(.6,.043),(.609,.061),(.598,.085)],'Walnut',32)
bake('pedestal','胡桃木圆桌',2,1)
start()
turn(0,0,0,[(.228,0),(.23,.037),(.183,.065),(.063,.083),(.045,.166),(.022,.22),(.022,1.35),(.051,1.40)],'Brass',16)
turn(0,0,1.202,[(.33,0),(.213,.39),(.207,.39),(.324,0)],'Washi',32)
for i in range(24):
    a=pi*i/12;rod((.329*cos(a),.329*sin(a),1.207),(.212*cos(a),.212*sin(a),1.59),.003,'Brass',n=4)
rod((0,0,1.58),(0,0,1.65),.024,'Brass')
bake('reading','黄铜落地灯',2,3)
for style,key,name in [(0,'canopy','架子床'),(1,'futon','和式铺床'),(2,'bed','软包双人床')]:
    start()
    high=[.38,.058,.29][style];wood=['Walnut','Cypress','Walnut'][style];cloth=['Plum','Indigo','OceanVelvet'][style]
    cube(0,0,high*.69,1.72,2.11,high*.62,wood,.013)
    if style!=1:
        for x,y in corners(.771,.956):cube(x,y,.095,.089,.089,.19,wood,.013)
    if style==0:
        for x,y in corners(.838,1.023):
            cube(x,y,1.025,.072,.072,2.05,wood,.008)
            cube(x,y,1.86,.082,.082,.053,'Gilt')
        for s in S:
            cube(s*.838,0,2, .059,2.011,.123,wood,.011)
            cube(0,s*1.023,2,1.622,.059,.123,wood,.011)
            for i in range(-6,7):cube(i*.119,s*1.023,1.997,.063,.066,.042,'Gilt')
        cube(0,.996,.741,1.62,.055,.722,wood,.008)
    if style==2:
        cube(0,1.035,.685,1.74,.15,1.047,wood,.041,segments=2)
        for i in range(7):cube((i-3)*.23,.964,.831,.228,.129,.69,cloth,.052,segments=2)
    cube(0,-.033,high+.089,1.59,1.941,.182,'Linen',.09,segments=2)
    cube(0,-.31,high+.237,1.62,1.402,.151,cloth,.073,segments=3)
    cube(0,.284,high+.332,1.608,.23,.067,'Linen',.032,segments=2)
    for s in S:cube(.39*s,.657,high+.28,.711,.42,.173,'Linen',.079,.045*s,3)
    bake(key,name,style,5)
start()
cube(0,0,.008,2.7,1.88,.016,'OceanVelvet')
for i,col in enumerate(['Saffron','Linen','Saffron']):
    a=1.3-i*.032;b=.89-i*.032
    for s in S:
        cube(s*a,0,.017,.012,2*b,.002,col)
        cube(0,s*b,.017,2*a-.012,.012,.002,col)
for x in [-1,0,1]:
    for i in range(4):
        a=i*pi/2+pi/4
        cube(x*.769+.19*cos(a),.19*sin(a),.017,.39,.031,.002,'Saffron',a+pi/2)
bake('carpet','菱纹地毯',2,4)

(out/'furniture.json').write_text(json.dumps({'items':manifest},ensure_ascii=False),encoding='utf8')
