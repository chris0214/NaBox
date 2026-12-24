using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEditor;
using U=NaRoom.StudioUI;

namespace NaRoom
{
    public sealed partial class NaRoomWindow
    {
        // Only generate visible tiles. Defer rendering outside the scene GUI
        // pass and never save thumbnail cameras or textures into the scene.
        readonly Dictionary<string,Texture2D> pictures=new Dictionary<string,Texture2D>();
        readonly Dictionary<string,Action<PreviewRenderUtility>> pending=new Dictionary<string,Action<PreviewRenderUtility>>();
        Layout pictureSource;

        void ForgetPictures()
        {
            EditorApplication.delayCall-=RenderPictures;
            foreach(var pic in pictures.Values) if(pic) DestroyImmediate(pic);
            pending.Clear();pictures.Clear();pictureSource=null;
        }
        Texture2D Picture(string key,Action<PreviewRenderUtility> draw)
        {
            if(pictureSource!=target.plan){ForgetPictures();pictureSource=target.plan;}
            if(pictures.TryGetValue(key,out var value))return value;
            if(pending.Count==0)EditorApplication.delayCall+=RenderPictures;
            pending[key]=draw;
            return null;
        }
        internal void RenderPictures()
        {
            EditorApplication.delayCall-=RenderPictures;
            if(!this || !target || !studio || target.plan!=pictureSource || EditorApplication.isPlayingOrWillChangePlaymode)
            {ForgetPictures();return;}
            if(dragging){EditorApplication.delayCall+=RenderPictures;return;}
            if(pending.Count==0)return;
            var render=new PreviewRenderUtility();
            try
            {
                var cam=render.camera;
                cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=new Color(.87f,.9f,.91f);
                cam.nearClipPlane=.025f;cam.farClipPlane=200;
                render.ambientColor=new Color(.72f,.73f,.75f);
                render.lights[0].intensity=1.25f;render.lights[0].transform.rotation=Quaternion.Euler(43,25,0);
                render.lights[1].intensity=.9f;render.lights[1].transform.rotation=Quaternion.Euler(15,-76,0);
                foreach(var item in pending.Take(8).ToArray())
                {
                    pending.Remove(item.Key);
                    if(pictures.Count>=64)
                    {
                        string oldest=pictures.Keys.First();
                        if(pictures[oldest])DestroyImmediate(pictures[oldest]);
                        pictures.Remove(oldest);
                    }
                    pictures[item.Key]=null;
                    bool room=item.Key.StartsWith("room",StringComparison.Ordinal);
                    render.BeginStaticPreview(new Rect(0,0,room?280:202,128));
                    Texture2D pic=null;
                    try {item.Value(render);}
                    finally {pic=render.EndStaticPreview();if(pic)pic.hideFlags=HideFlags.HideAndDontSave;pictures[item.Key]=pic;}
                }
            }
            finally
            {
                render.Cleanup();
                if(pending.Count!=0)EditorApplication.delayCall+=RenderPictures;
                SceneView.RepaintAll();Repaint();
            }
        }
        Texture2D RoomImage(Room room)=>Picture("room"+room.id,render=>
        {
            var cam=render.camera;cam.orthographic=false;cam.fieldOfView=61;
            var r=target.plan.Interior(room);
            float width=.001f*(r.x1-r.x0),depth=.001f*(r.z1-r.z0);
            var center=SiteWorld(Pos((r.x0+r.x1)/2,(r.z0+r.z1)/2));
            var along=depth<width*.55f?Vector3.right:Vector3.forward;
            float far=along==Vector3.right?width:depth;
            cam.transform.position=center-SiteDir(along)*(far*.44f)+Vector3.up*1.54f;
            cam.transform.LookAt(center+Vector3.up*.99f);
            foreach(var obj in target.owned.Concat(target.architecture).Distinct())
            {
                if(!obj)continue;
                var mf=obj.GetComponent<MeshFilter>();var mr=obj.GetComponent<MeshRenderer>();
                if(!mf || !mr || !mf.sharedMesh)continue;
                var mat=mr.sharedMaterials;
                for(int i=0;i<Math.Min(mf.sharedMesh.subMeshCount,mat.Length);i++)
                    if(mat[i])render.DrawMesh(mf.sharedMesh,obj.transform.localToWorldMatrix,mat[i],i);
            }
            cam.Render();
        });
        Texture2D FrameImage(Fixture f)=>Picture($"frame-{f.id}-{f.craft}-{f.style}-{f.shut}",render=>
        {
            var palette=SceneBuilder.Palette(target);
            var builder=FixtureMesh.Build(target.plan,f);
            var mesh=builder.Bake("款式预览");
            try
            {
                var b=mesh.bounds;
                var port=target.plan.PortalAt(f.anchor);
                var cam=render.camera;cam.orthographic=true;
                cam.orthographicSize=Mathf.Max(.1f,b.extents.y,Mathf.Max(b.extents.x,b.extents.z)*.65f)*1.12f;
                var direction=port.path.free?-WallNormal(port.path,(port.left+port.right)*.5f):port.vertical?Vector3.left:Vector3.back;
                if(f.kind==FixtureKind.Door && f.style>0 && !f.DoorClosed && f.craft!=Craft.Kyoto)
                {
                    // Face the open leaf obliquely so single and double doors
                    // do not both look like an empty opening in the picker.
                    var along=port.path.free?AlongWall(port.path,(port.left+port.right)*.5f):port.vertical?Vector3.forward:Vector3.right;
                    direction=(direction*(f.reverse?1:-1)+along*.84f+Vector3.up*.22f).normalized;
                    cam.orthographicSize=Mathf.Max(cam.orthographicSize,b.extents.magnitude*.85f);
                }
                cam.transform.position=b.center+direction*Mathf.Max(1,b.size.magnitude);
                cam.transform.LookAt(b.center);
                int i=0;foreach(int slot in builder.Slots)render.DrawMesh(mesh,Matrix4x4.identity,palette[slot],i++);
                cam.Render();
            }
            finally {DestroyImmediate(mesh);}
        });
        int FrameOptions()
        {
            var names=Profiles(draft);
            int result=-1;Rect row=default;
            for(int i=0;i<names.Length;i++)
            {
                if(i%2==0)row=U.Row(116);
                float width=(row.width+4)/2;
                var tile=new Rect(row.x+i%2*width,row.y,width-4,111);
                if(GUI.Button(tile,GUIContent.none,GUIStyle.none))result=i;
                if(Event.current.type!=EventType.Repaint)continue;
                var f=WithStyle(draft,i);
                bool active=draft.style==i;
                U.Fill(tile,active?U.Mint:U.Panel);
                var img=new Rect(tile.x+3,tile.y+3,tile.width-6,80);
                var pic=FrameImage(f);
                U.Fill(img,new Color(.87f,.9f,.91f));
                if(pic)GUI.DrawTexture(img,pic,ScaleMode.ScaleToFit);
                U.Label(new Rect(tile.x,tile.y+83,tile.width,27),names[i],active?U.Text:Color.white);
            }
            return result;
        }
    }
}
