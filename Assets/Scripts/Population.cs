using UnityEngine;
using System;

[System.Serializable]
public class Population
{
    public int count;
    public int growthProgress; // Tracks turns until next growth
    public int growthRate = 3; // Number of turns between growth
    public float happiness; // Will be used for attributes later
    public float productivity; // Will be used for attributes later

    public Population()
    {
        count = 1; // Start with 1 pop
        growthProgress = 0;
        happiness = 1.0f;
        productivity = 1.0f;
    }

    public void OnTurnEnd()
    {
        growthProgress++;
        if (growthProgress >= growthRate)
        {
            count++;
            growthProgress = 0;
        }
    }

    public float GetResourceMultiplier()
    {
        return count * productivity;
    }
} 