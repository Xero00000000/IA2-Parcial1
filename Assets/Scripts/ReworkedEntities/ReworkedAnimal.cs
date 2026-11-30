using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using IA2;

public class ReworkedAnimal<T> : GridEntity
{
    private enum AnimalInput
    {
        NeedFood,
        NeedWater,
        NeedRest,
        NeedsSatisfied,
        Die
    }

    [Header("Needs")]
    [SerializeField] private float maxHunger = 50f;
    [SerializeField] private float maxThirst = 50f;
    [SerializeField] private float maxEnergy = 50f;
    [SerializeField] private float currentHunger = 50f;
    [SerializeField] private float currentThirst = 50f;
    [SerializeField] private float currentEnergy = 50f;
    [SerializeField] private float hungerDrainSpeed = 1f;
    [SerializeField] private float thirstDrainSpeed = 1f;
    [SerializeField] private float energyDrainSpeed = 1f;
    [SerializeField] private float needsThreshold = 20f;
    [SerializeField] private int biteSize = 1;

    [Header("Grid Movement")]
    [SerializeField] private bool aquatic;
    [SerializeField] private SpatialGrid targetGrid;
    [SerializeField] private float detectionRadius = 40f;
    [SerializeField] private float maxWalkSpeed = 15f;
    [SerializeField] private float stoppingDistance = 0.25f;
    [SerializeField] private float waterRecoverySpeed = 15f;
    [SerializeField] private float restRecoverySpeed = 15f;

    
    private int pathIndex;
    
    private readonly List<Vector2Int> path = new List<Vector2Int>();
    private Vector2Int pathGoal = new Vector2Int(int.MinValue, int.MinValue);
    private Vector2Int? waterTarget;
    private Vector2Int? restTarget;
    private readonly List<T> foodTargets = new List<T>();

    protected override void Awake()
    {
        base.Awake();

        if (targetGrid == null)
            targetGrid = FindFirstObjectByType<SpatialGrid>();

        InitializeStateMachine();
    }

    protected override void Update()
    {
        if (dead)
            return;

        DrainNeeds();

        if (currentHunger <= 0f ||
            currentThirst <= 0f ||
            currentEnergy <= 0f)
        {
            Die();
            return;
        }

        /*
        FindFood();
        FindWater();
        FindRest();
        SelectNeedState();
        */

        fsm.Update();
        base.Update();
    }
}
