using UnityEngine;

[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class CityVisual : MonoBehaviour
{
    private Mesh mesh;
    private MeshFilter meshFilter;
    private MeshRenderer meshRenderer;

    [Header("City Appearance")]
    public float size = 0.8f; // Size of the city sprite
    public float height = 0.2f; // Height above the hex
    public Material cityMaterial; // Material with the city sprite

    private void Awake()
    {
        meshFilter = GetComponent<MeshFilter>();
        meshRenderer = GetComponent<MeshRenderer>();
        CreateCityMesh();
    }

    private void CreateCityMesh()
    {
        // Create a quad for the city using serialized size/height

        Vector3[] vertices = new Vector3[]
        {
            new Vector3(-size, height, -size),
            new Vector3(size, height, -size),
            new Vector3(size, height, size),
            new Vector3(-size, height, size)
        };

        int[] triangles = new int[]
        {
            0, 2, 1,
            0, 3, 2
        };

        Vector2[] uv = new Vector2[]
        {
            new Vector2(0, 0),
            new Vector2(1, 0),
            new Vector2(1, 1),
            new Vector2(0, 1)
        };

        mesh = new Mesh();
        mesh.vertices = vertices;
        mesh.triangles = triangles;
        mesh.uv = uv;
        mesh.RecalculateNormals();

        meshFilter.mesh = mesh;
        
        // Set the material
        if (cityMaterial != null)
        {
            meshRenderer.material = cityMaterial;
        }
    }

    public void SetMaterial(Material material)
    {
        cityMaterial = material;
        if (meshRenderer != null)
        {
            meshRenderer.material = material;
        }
    }
} 