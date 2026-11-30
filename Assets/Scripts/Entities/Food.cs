using UnityEngine;

public abstract class Food : MonoBehaviour
{
    public int servings;
    public float filling;

    protected virtual void Awake()
    {
        // La comida tiene que estar en la grilla para que los animales la encuentren
        if (GetComponent<GridEntity>() == null)
            gameObject.AddComponent<GridEntity>();
    }

    public virtual void Eaten(int bite)
    {
        servings -= bite;
        if (servings <= 0)
        {
            Spent();
        }
    }

    public abstract void Spent();
}
