
using System;
using UnityEngine;

public class GridEntity : MonoBehaviour
{
    public event Action<GridEntity> OnMove = delegate { };
    public Vector3 velocity = Vector3.zero;
    public bool onGrid;
    private Renderer _rend;

    protected virtual void Awake()
    {
        _rend = GetComponent<Renderer>();
    }

    protected virtual void Update()
    {
        if (_rend != null)
            _rend.material.color = onGrid ? Color.red : Color.grey;
        
        transform.position += velocity * Time.deltaTime;
        OnMove(this);
    }

    protected virtual void LateUpdate()
    {
        LateUpdate();
    }

    protected virtual void FixedUpdate()
    {
        FixedUpdate();
    }
}
