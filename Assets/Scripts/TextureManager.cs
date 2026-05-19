using UnityEngine;

public class TextureManager : MonoBehaviour
{
    public static TextureManager Instance { get; private set; }

    [System.Serializable]
    public class TerrainTexture
    {
        public HexCell.TerrainType type;
        public Material material;
    }

    public TerrainTexture[] terrainTextures;

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
        }
        else
        {
            Destroy(gameObject);
        }
    }

    public Material GetMaterialForTerrain(HexCell.TerrainType type)
    {
        foreach (var terrainTexture in terrainTextures)
        {
            if (terrainTexture.type == type)
            {
                return terrainTexture.material;
            }
        }
        return null;
    }
} 