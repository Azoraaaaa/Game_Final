using System;
using UnityEngine;
using Game.Maps;

// Level data only. The atlas has no references to the current player or quest state.
[CreateAssetMenu(fileName = "Atlas", menuName = "Maps/Region atlas")]
public sealed class MapAtlas : ScriptableObject
{
    [Serializable]
    internal struct Place
    {
        public string id;
        public string caption;
    }

    [Serializable]
    internal struct Label
    {
        public string caption;
        public Vector2 position;
    }

    [Header("Region")]
    [SerializeField] internal string chapter;
    [SerializeField] internal string region;
    [SerializeField] internal Rect bounds = new(0, 0, 300, 300);
    [SerializeField] internal Place[] places;
    [SerializeField] internal Label[] labels;
    [Tooltip("Optional guidance for surveyed detours. Goal is the quest, gem or page key.")]
    [SerializeField] internal MapTrail[] trails;
    [Header("Chart layers")]
    [SerializeField] internal Texture2D lower;
    [SerializeField] internal Texture2D upper;
    [SerializeField] internal float splitHeight;
    [SerializeField] internal string lowerName;
    [SerializeField] internal string upperName;
    [Header("Art")]
    [SerializeField] internal Texture2D symbols;
    [SerializeField] internal Font heading;

#if UNITY_EDITOR
    [Header("Editor bake source")]
    public TerrainData terrainSource;
    public float terrainBaseY;
    public MapTrail[] SurveyTrails => trails;
    public enum Survey { HomeIsland = 1, Strait, Ruins }
    public Survey survey = Survey.HomeIsland;
#endif

    public Rect Bounds => bounds;
    internal bool HasFloors => upper != null;
    internal bool Upstairs(float y) => HasFloors && y >= splitHeight;
    internal string FloorName(bool high) => high ? upperName : lowerName;
    internal Texture2D Texture(bool high) => high && HasFloors ? upper : lower;
    internal Rect TextureBounds => MapViewport.Expand(bounds);

    internal string PlaceName(string id)
    {
        if (places != null)
            foreach (var place in places)
                if (place.id == id) return place.caption;
        return id;
    }
}
