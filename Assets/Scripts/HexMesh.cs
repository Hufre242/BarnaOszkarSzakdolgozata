using UnityEngine;
using System.Collections.Generic;

[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class HexMesh : MonoBehaviour
{
    private Mesh mesh;
    private MeshCollider meshCollider;
    private List<Vector3> vertices;
    private List<int> triangles;
    private List<Vector2> uvs;

    // Minimal overlap to prevent gaps
    private const float OVERLAP_FACTOR = 1.0001f;

    private void Awake()
    {
        Debug.Log("HexMesh: Awake called");
        GetComponent<MeshFilter>().mesh = mesh = new Mesh();
        meshCollider = gameObject.AddComponent<MeshCollider>();
        mesh.name = "Hex Mesh";
        vertices = new List<Vector3>();
        triangles = new List<int>();
        uvs = new List<Vector2>();
        CreateHexMesh();
    }

    private void CreateHexMesh()
    {
        Debug.Log("HexMesh: Creating hex mesh");
        mesh.Clear();
        vertices.Clear();
        triangles.Clear();
        uvs.Clear();

        // Add center vertex
        vertices.Add(Vector3.zero);
        uvs.Add(new Vector2(0.5f, 0.5f));

        // Create the 6 corners of the hexagon
        for (int i = 0; i < 6; i++)
        {
            float angle = i * Mathf.PI / 3f;
            // Make the hexagon slightly larger to ensure no gaps
            float x = OVERLAP_FACTOR * Mathf.Cos(angle);
            float z = OVERLAP_FACTOR * Mathf.Sin(angle);
            vertices.Add(new Vector3(x, 0f, z));
            
            // Calculate UV coordinates (keep UVs unchanged to prevent texture stretching)
            float u = (Mathf.Cos(angle) * 0.5f) + 0.5f;
            float v = (Mathf.Sin(angle) * 0.5f) + 0.5f;
            uvs.Add(new Vector2(u, v));
        }

        // Create triangles - fan from center
        for (int i = 1; i <= 5; i++)
        {
            triangles.Add(0);
            triangles.Add(i);
            triangles.Add(i + 1);
        }
        // Complete the last triangle
        triangles.Add(0);
        triangles.Add(6);
        triangles.Add(1);

        mesh.vertices = vertices.ToArray();
        mesh.triangles = triangles.ToArray();
        mesh.uv = uvs.ToArray();
        mesh.RecalculateNormals();
        meshCollider.sharedMesh = mesh;

        Debug.Log($"HexMesh: Created mesh with {vertices.Count} vertices and {triangles.Count / 3} triangles");
    }

    public void Triangulate(HexCell cell)
    {
        Debug.Log($"HexMesh: Triangulating cell at {cell.gridPosition}");
        // Update mesh if needed
        if (cell != null)
        {
            CreateHexMesh();
        }
    }
}

public static class HexMetrics
{
    public const float outerRadius = 1f;
    public const float innerRadius = outerRadius * 0.866025404f;

    public static Vector3[] corners = {
        new Vector3(0f, 0f, outerRadius),
        new Vector3(innerRadius, 0f, 0.5f * outerRadius),
        new Vector3(innerRadius, 0f, -0.5f * outerRadius),
        new Vector3(0f, 0f, -outerRadius),
        new Vector3(-innerRadius, 0f, -0.5f * outerRadius),
        new Vector3(-innerRadius, 0f, 0.5f * outerRadius),
        new Vector3(0f, 0f, outerRadius)
    };
} 