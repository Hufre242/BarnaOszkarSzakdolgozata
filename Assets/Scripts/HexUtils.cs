using UnityEngine;

public static class HexUtils
{
    public static int HexDistance(Vector3Int a, Vector3Int b)
    {
        int dx = Mathf.Abs(a.x - b.x);
        int dy = Mathf.Abs(a.y - b.y);
        int dz = Mathf.Abs(a.z - b.z);
        return (dx + dy + dz) / 2;
    }
}


