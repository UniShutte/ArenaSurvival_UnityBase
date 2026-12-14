using System;
using UnityEngine;

namespace ArenaSurvival.Combat
{
    public enum GroundSurface { Soil, Gravel, Slabs }

    /// <summary>Определяет поверхность по весам покраски Terrain в точке контакта.</summary>
    [RequireComponent(typeof(TerrainCollider))]
    public sealed class TerrainContactSurface : MonoBehaviour
    {
        [SerializeField] private TerrainLayer[] gravelLayers;
        [SerializeField] private TerrainLayer[] slabLayers;

        private TerrainData data;
        private GroundSurface[] layers;

        private void Awake()
        {
            data = GetComponent<TerrainCollider>().terrainData;
            if (data == null) return;
            var terrainLayers = data.terrainLayers;
            layers = new GroundSurface[terrainLayers.Length];
            for (int i = 0; i < layers.Length; i++)
            {
                if (slabLayers != null && Array.IndexOf(slabLayers, terrainLayers[i]) >= 0)
                    layers[i] = GroundSurface.Slabs;
                else if (gravelLayers != null && Array.IndexOf(gravelLayers, terrainLayers[i]) >= 0)
                    layers[i] = GroundSurface.Gravel;
            }
        }

        public GroundSurface Sample(Vector3 worldPoint)
        {
            if (data == null || layers == null || layers.Length == 0) return GroundSurface.Soil;
            Vector3 point = transform.InverseTransformPoint(worldPoint);
            int x = Mathf.Clamp(Mathf.FloorToInt(point.x / data.size.x * data.alphamapWidth), 0, data.alphamapWidth - 1);
            int y = Mathf.Clamp(Mathf.FloorToInt(point.z / data.size.z * data.alphamapHeight), 0, data.alphamapHeight - 1);
            var weights = data.GetAlphamaps(x, y, 1, 1);
            float soil = 0f, gravel = 0f, slabs = 0f;
            for (int i = 0; i < layers.Length; i++)
                switch (layers[i])
                {
                    case GroundSurface.Gravel: gravel += weights[0, 0, i]; break;
                    case GroundSurface.Slabs: slabs += weights[0, 0, i]; break;
                    default: soil += weights[0, 0, i]; break;
                }
            if (slabs >= gravel && slabs > soil) return GroundSurface.Slabs;
            return gravel > soil ? GroundSurface.Gravel : GroundSurface.Soil;
        }

        public static GroundSurface Resolve(Collider surface, Vector3 point)
        {
            if (surface == null) return GroundSurface.Soil;
            if (surface.TryGetComponent(out TerrainContactSurface terrain)) return terrain.Sample(point);
            return surface.GetComponentInParent<StoneSurface>() != null ? GroundSurface.Slabs : GroundSurface.Soil;
        }
    }
}
