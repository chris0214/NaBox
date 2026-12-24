#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEngine;

namespace NaRoom
{
    [DisallowMultipleComponent, AddComponentMenu("")]
    public sealed class NaRoomDocument : MonoBehaviour
    {
        [HideInInspector] public Layout plan = new Layout();
        [HideInInspector] public GameObject output;
        [HideInInspector] public NaRoomDocument above,below;
        [HideInInspector] public int level;
        [HideInInspector] public Vector3 siteOrigin;
        [HideInInspector] public float siteYaw;
        [HideInInspector] public string siteName;
        public Vector3 Offset=>siteOrigin+Vector3.up*(level*Layout.StoreyRise*.001f);
        public Quaternion Turn=>Quaternion.Euler(0,siteYaw,0);
        public Matrix4x4 Pose=>Matrix4x4.TRS(Offset,Turn,Vector3.one);
        [HideInInspector] public Material plaster,plinth;
        [HideInInspector] public List<GameObject> owned = new List<GameObject>();
        [HideInInspector] public List<GameObject> ceilings = new List<GameObject>();
        [HideInInspector] public List<GameObject> architecture = new List<GameObject>();
        [HideInInspector] public List<Mesh> builtMeshes = new List<Mesh>();
        [HideInInspector] public List<MeshCollider> builtColliders = new List<MeshCollider>();
        [HideInInspector] public List<Component> openingParts = new List<Component>();
        [HideInInspector] public List<Component> stationParts = new List<Component>();
        [HideInInspector] public List<LODGroup> roofGroups = new List<LODGroup>();
        [HideInInspector] public List<MeshRenderer> roofDistant = new List<MeshRenderer>();
    }
}
#endif
