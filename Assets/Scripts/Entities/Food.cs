using UnityEngine;

public abstract class Food : MonoBehaviour
{
    public int servings;
    public float filling;

    public virtual void Eaten(int bite)
    {
        servings -= bite;
        if (servings >= 0)
        {
            Spent();
        }
    }

    public abstract void Spent();
}
