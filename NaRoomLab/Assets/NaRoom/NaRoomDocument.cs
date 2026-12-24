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
        public Vector3 Offset=>Vector3.up*(level*Layout.StoreyRise*.001f);
        [HideInInspector] public Material plaster,plinth;
        [HideInInspector] public List<GameObject> owned = new List<GameObject>();
        [HideInInspector] public List<GameObject> ceilings = new List<GameObject>();
        [HideInInspector] public List<GameObject> architecture = new List<GameObject>();
        [HideInInspector] public List<Mesh> builtMeshes = new List<Mesh>();
        [HideInInspector] public List<MeshCollider> builtColliders = new List<MeshCollider>();
        [HideInInspector] public List<Component> stationParts = new List<Component>();
        [HideInInspector] public List<LODGroup> roofGroups = new List<LODGroup>();
        [HideInInspector] public List<MeshRenderer> roofDistant = new List<MeshRenderer>();
    }
}
#endif
