using UnityEngine;

public class Meat : Food
{
    public override void Spent()
    {
        Destroy(gameObject);
    }
}
