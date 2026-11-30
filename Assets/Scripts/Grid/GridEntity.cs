using System;
using UnityEngine;

public class GridEntity : MonoBehaviour
{
    public event Action<GridEntity> OnMove = delegate { };
    public Vector3 velocity = new Vector3(0, 0, 0);
    public bool onGrid;
    Renderer _rend;

     void Awake()
    {
        _rend = GetComponent<Renderer>();
    }

    void Update()
    {
        if (onGrid)
            _rend.material.color = Color.red;
        else
            _rend.material.color = Color.grey;

        //hacer que solo se mueva cuando tiene que
        transform.position += velocity * Time.deltaTime;
        OnMove(this);
    }
}
