
using System;
using UnityEngine;

public class GridEntity : MonoBehaviour
{
    public event Action<GridEntity> OnMove = delegate { };
    public Vector3 velocity = Vector3.zero;
    public bool onGrid;
    private Renderer _rend;
    private SpatialGrid _grid;

    protected virtual void Awake()
    {
        _rend = GetComponent<Renderer>();
    }

    // Cada entidad se registra sola en la grilla, sin importar si es hija del objeto Grid
    protected virtual void Start()
    {
        _grid = FindFirstObjectByType<SpatialGrid>();

        if (_grid != null)
            _grid.Register(this);
    }

    protected virtual void OnDestroy()
    {
        if (_grid != null)
            _grid.Unregister(this);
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
        
    }

    protected virtual void FixedUpdate()
    {
        
    }
}
