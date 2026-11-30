using IA2;
using System;
using System.Collections.Generic;
using System.Linq;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.Rendering;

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

    private EventFSM<AnimalInput> fsm;
    private State<AnimalInput> idleState;
    private State<AnimalInput> foodState;
    private State<AnimalInput> waterState;
    private State<AnimalInput> restState;
    private State<AnimalInput> deadState;

    
    private bool drinking;
    private bool resting;
    private bool dead;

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

        if (currentHunger <= 0f ||
            currentThirst <= 0f ||
            currentEnergy <= 0f)
        {
            Die();
            return;
        }

        FindNeed();

        /*
        FindFood();
        FindWater();
        FindRest();
        SelectNeedState();
        */

        fsm.Update();
        base.Update();
    }

    protected override void LateUpdate()
    {
        DrainNeeds();
        base.LateUpdate();
    }

    protected override void FixedUpdate()
    {
        //DrainNeeds();
        base.FixedUpdate();
    }

    private void InitializeStateMachine()
    {
        idleState = new State<AnimalInput>("Idle");
        foodState = new State<AnimalInput>("Seeking food");
        waterState = new State<AnimalInput>("Seeking water");
        restState = new State<AnimalInput>("Seeking rest");
        deadState = new State<AnimalInput>("Dead");

        ConfigureTransitions(idleState);
        ConfigureTransitions(foodState);
        ConfigureTransitions(waterState);
        ConfigureTransitions(restState);
        StateConfigurer.Create(deadState).Done();

        idleState.OnUpdate += Wander;
        foodState.OnUpdate += SeekFood;
        waterState.OnUpdate += SeekWater;
        restState.OnUpdate += SeekRest;
        deadState.OnEnter += _ => Destroy(gameObject);

        fsm = new EventFSM<AnimalInput>(idleState);
    }

    private void ConfigureTransitions(State<AnimalInput> state)
    {
        StateConfigurer.Create(state)
            .SetTransition(AnimalInput.NeedFood, foodState)
            .SetTransition(AnimalInput.NeedWater, waterState)
            .SetTransition(AnimalInput.NeedRest, restState)
            .SetTransition(AnimalInput.NeedsSatisfied, idleState)
            .SetTransition(AnimalInput.Die, deadState)
            .Done();
    }

    private void DrainNeeds()
    {
        currentHunger -= hungerDrainSpeed * Time.deltaTime;

        if (!drinking)
            currentThirst -= thirstDrainSpeed * Time.deltaTime;

        if (!resting)
            currentEnergy -= energyDrainSpeed * Time.deltaTime;
    }

    private void SelectNeedState()
    {
        if (currentHunger > needsThreshold &&
            currentThirst > needsThreshold &&
            currentEnergy > needsThreshold)
        {
            SwitchState(AnimalInput.NeedsSatisfied, idleState);
            return;
        }

        float hungerRatio =
            maxHunger > 0f ? currentHunger / maxHunger : 1f;

        float thirstRatio =
            maxThirst > 0f ? currentThirst / maxThirst : 1f;

        float energyRatio =
            maxEnergy > 0f ? currentEnergy / maxEnergy : 1f;

        if (thirstRatio <= hungerRatio &&
            thirstRatio <= energyRatio &&
            waterTarget.HasValue)
        {
            SwitchState(AnimalInput.NeedWater, waterState);
        }
        else if (hungerRatio <= energyRatio &&
                 foodTargets.Count > 0)
        {
            SwitchState(AnimalInput.NeedFood, foodState);
        }
        else if (restTarget.HasValue)
        {
            SwitchState(AnimalInput.NeedRest, restState);
        }
        else
        {
            SwitchState(AnimalInput.NeedsSatisfied, idleState);
        }
    }

    private void SwitchState(
        AnimalInput input,
        State<AnimalInput> target)
    {
        if (fsm == null || fsm.Current == target)
            return;

        ClearPath();
        resting = false;
        fsm.SendInput(input);
    }
}
