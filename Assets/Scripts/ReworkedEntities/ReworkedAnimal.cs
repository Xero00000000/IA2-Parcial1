using IA2;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public class ReworkedAnimal<T> : GridEntity, IGridAnimal where T : Food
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
    [SerializeField] private float pathRepathInterval = 0.35f;
    [SerializeField] private float resourceSearchInterval = 0.35f;
    [SerializeField] private float eatInterval = 0.5f;
    [SerializeField] private float eatDistance = 2f;

    private int pathIndex;
    private float nextPathAllowedTime;
    private float nextWaterSearchTime;
    private float nextRestSearchTime;
    private float nextEatTime;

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

    private AnimalSounds sounds;

    private bool drinking;
    private bool resting;
    private bool dead;

    protected override void Awake()
    {
        base.Awake();

        if (targetGrid == null)
            targetGrid = FindFirstObjectByType<SpatialGrid>();

        sounds = GetComponent<AnimalSounds>();
        if (sounds == null)
            sounds = gameObject.AddComponent<AnimalSounds>();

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

        SelectNeedState();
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
        if (currentThirst >= maxThirst)
        {
            drinking = false;
        }
        if (currentEnergy >= maxEnergy)
        {
            resting = false;
        }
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

        idleState.OnEnter += _ =>
        {
            drinking = false;
            resting = false;
            sounds.PlayIdle();
        };

        foodState.OnEnter += _ =>
        {
            drinking = false;
            resting = false;
            sounds.PlaySeekFood();
        };

        waterState.OnEnter += _ =>
        {
            resting = false;
            nextWaterSearchTime = 0f;
            sounds.PlaySeekWater();
        };

        restState.OnEnter += _ =>
        {
            drinking = false;
            nextRestSearchTime = 0f;
            sounds.PlaySeekRest();
        };

        idleState.OnUpdate += Wander;

        foodState.OnUpdate += () =>
        {
            FindFood();

            T target = foodTargets.FirstOrDefault(food =>
                food != null &&
                food.servings > 0);

            if (target == null)
            {
                // No hay comida a la vista: seguir buscando en vez de quedarse quieto
                Wander();
                return;
            }

            Vector2Int current = CellAt(transform.position);
            Vector2Int foodCell = CellAt(target.transform.position);
            Vector2Int goal = foodCell;

            if (!IsTraversable(foodCell, false))
            {
                Vector2Int? fallbackCell = FindAdjacentTraversableCell(foodCell, false);
                if (!fallbackCell.HasValue)
                {
                    Wander();
                    return;
                }
                goal = fallbackCell.Value;
            }

            if (current == goal)
            {
                Vector3 toFood = target.transform.position - transform.position;
                toFood.y = 0f;

                // Las celdas son grandes: dentro de la celda camina hasta el alimento
                if (goal == foodCell && toFood.sqrMagnitude > eatDistance * eatDistance)
                {
                    velocity = toFood.normalized * maxWalkSpeed;
                    transform.forward = toFood.normalized;
                    return;
                }

                velocity = Vector3.zero;
                TryEat(target);
                return;
            }

            MoveToCell(goal, false);
        };

        waterState.OnUpdate += () =>
        {
            if (!waterTarget.HasValue ||
                !IsTraversable(waterTarget.Value, false) ||
                Time.time >= nextWaterSearchTime)
            {
                FindWater();
                nextWaterSearchTime = Time.time + resourceSearchInterval;
            }

            if (!waterTarget.HasValue)
            {
                drinking = false;
                velocity = Vector3.zero;
                return;
            }

            Vector2Int current = CellAt(transform.position);

            if (current == waterTarget.Value)
            {
                drinking = true;
                velocity = Vector3.zero;
                sounds.PlayDrink();
                currentThirst = Mathf.Min(
                    maxThirst,
                    currentThirst + waterRecoverySpeed * Time.deltaTime);
                return;
            }

            drinking = false;
            MoveToCell(waterTarget.Value, false);
        };

        restState.OnUpdate += () =>
        {
            if (!restTarget.HasValue ||
                !IsTraversable(restTarget.Value, false) ||
                Time.time >= nextRestSearchTime)
            {
                FindRest();
                nextRestSearchTime = Time.time + resourceSearchInterval;
            }

            if (!restTarget.HasValue)
            {
                resting = false;
                velocity = Vector3.zero;
                return;
            }

            Vector2Int current = CellAt(transform.position);

            if (current == restTarget.Value)
            {
                resting = true;
                velocity = Vector3.zero;
                sounds.PlaySleep();
                currentEnergy = Mathf.Min(
                    maxEnergy,
                    currentEnergy + restRecoverySpeed * Time.deltaTime);
                return;
            }

            resting = false;
            MoveToCell(restTarget.Value, false);
        };

        deadState.OnEnter += _ =>
        {
            sounds.PlayDie();
            Destroy(gameObject);
        };

        fsm = new EventFSM<AnimalInput>(idleState, $"{GetType().Name} - {name}", this);
    }

    private void Wander()
    {
        if (targetGrid == null)
        {
            velocity = Vector3.zero;
            return;
        }

        Vector2Int current = CellAt(transform.position);

        if (!IsWalkable(current))
        {
            velocity = Vector3.zero;
            return;
        }

        if (path.Count == 0 || pathIndex >= path.Count)
        {
            var candidates = new List<Vector2Int>();

            for (int row = 0; row < targetGrid.height; row++)
            {
                for (int column = 0; column < targetGrid.width; column++)
                {
                    Vector2Int cell = new Vector2Int(column, row);

                    if (!IsWalkable(cell))
                        continue;

                    if (targetGrid.IsCellCongested(column, row, this))
                        continue;

                    candidates.Add(cell);
                }
            }

            if (candidates.Count == 0)
            {
                velocity = Vector3.zero;
                return;
            }

            Vector2Int randomCell = candidates[UnityEngine.Random.Range(0, candidates.Count)];
            MoveToCell(randomCell, false);
        }
        else
        {
            FollowPath();
        }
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
        bool hungry = currentHunger <= needsThreshold;
        bool thirsty = currentThirst <= needsThreshold;
        bool tired = currentEnergy <= needsThreshold;

        // Si ya esta satisfaciendo una necesidad, la completa hasta el maximo,
        // salvo que otra necesidad se vuelva urgente
        if (fsm.Current == foodState && currentHunger < maxHunger && !thirsty && !tired)
            return;
        if (fsm.Current == waterState && currentThirst < maxThirst && !hungry && !tired)
            return;
        if (fsm.Current == restState && currentEnergy < maxEnergy && !hungry && !thirsty)
            return;

        if (!hungry && !thirsty && !tired)
        {
            SwitchState(AnimalInput.NeedsSatisfied, idleState);
            return;
        }

        float hungerRatio = maxHunger > 0f ? currentHunger / maxHunger : 1f;
        float thirstRatio = maxThirst > 0f ? currentThirst / maxThirst : 1f;
        float energyRatio = maxEnergy > 0f ? currentEnergy / maxEnergy : 1f;

        if (thirstRatio <= hungerRatio &&
            thirstRatio <= energyRatio &&
            currentThirst <= needsThreshold)
        {
            SwitchState(AnimalInput.NeedWater, waterState);
        }
        else if (hungerRatio <= energyRatio &&
                 currentHunger <= needsThreshold)
        {
            SwitchState(AnimalInput.NeedFood, foodState);
        }
        else if (currentEnergy <= needsThreshold)
        {
            SwitchState(AnimalInput.NeedRest, restState);
        }
        else
        {
            SwitchState(AnimalInput.NeedsSatisfied, idleState);
        }
    }

    private void SwitchState(AnimalInput input, State<AnimalInput> target)
    {
        if (fsm == null || fsm.Current == target)
            return;

        ClearPath();
        fsm.SendInput(input);
    }

    private void ClearPath()
    {
        path.Clear();
        pathIndex = 0;
        pathGoal = new Vector2Int(int.MinValue, int.MinValue);
        nextPathAllowedTime = 0f;
    }

    private Vector2Int CellAt(Vector3 position)
    {
        if (targetGrid == null)
            return new Vector2Int(-1, -1);

        return targetGrid.GetCellCoordinates(position);
    }

    private bool IsWalkable(Vector2Int cell)
    {
        return aquatic
            ? IsWater(cell)
            : IsEarth(cell);
    }

    private bool IsEarth(Vector2Int cell)
    {
        return targetGrid != null &&
            targetGrid.IsCellType(cell.x, cell.y, SpatialGrid.CellType.Earth);
    }

    private bool IsWater(Vector2Int cell)
    {
        return targetGrid != null &&
            targetGrid.IsCellType(cell.x, cell.y, SpatialGrid.CellType.Water);
    }

    public virtual void Die()
    {
        if (dead)
            return;

        dead = true;
        drinking = false;
        resting = false;
        velocity = Vector3.zero;

        if (fsm != null)
            fsm.SendInput(AnimalInput.Die);
        else
            Destroy(gameObject);
    }

    public virtual void FindFood()
    {
        foodTargets.Clear();

        foodTargets.AddRange(
            QueryNearbyEntities()
                .Select(entity => entity.GetComponent<T>())
                .Where(food => food != null && food.servings > 0)
                .OrderBy(food => (food.transform.position - transform.position).sqrMagnitude));
    }

    public virtual void FindWater()
    {
        waterTarget = null;

        if (targetGrid == null)
            return;

        Vector2Int start = CellAt(transform.position);
        int shortestLength = int.MaxValue;

        for (int row = 0; row < targetGrid.height; row++)
        {
            for (int column = 0; column < targetGrid.width; column++)
            {
                if (!targetGrid.IsCellType(column, row, SpatialGrid.CellType.Water))
                    continue;

                Vector2Int waterCell = new Vector2Int(column, row);

                IEnumerable<Vector2Int> candidates = aquatic
                    ? new[] { waterCell }
                    : Enumerable.Range(-1, 3)
                        .SelectMany(x => Enumerable.Range(-1, 3)
                            .Select(y => new Vector2Int(waterCell.x + x, waterCell.y + y)))
                        .Where(IsEarth);

                foreach (Vector2Int candidate in candidates)
                {
                    if (!TryBuildPath(start, candidate, out List<Vector2Int> candidatePath, false))
                        continue;

                    if (candidatePath.Count < shortestLength)
                    {
                        shortestLength = candidatePath.Count;
                        waterTarget = candidate;
                    }
                }
            }
        }
    }

    public virtual void FindRest()
    {
        restTarget = null;

        if (targetGrid == null)
            return;

        Vector2Int start = CellAt(transform.position);
        int shortestLength = int.MaxValue;

        for (int row = 0; row < targetGrid.height; row++)
        {
            for (int column = 0; column < targetGrid.width; column++)
            {
                Vector2Int candidate = new Vector2Int(column, row);

                if (!IsWalkable(candidate))
                    continue;

                if (targetGrid.IsCellCongested(column, row, this))
                    continue;

                if (!TryBuildPath(start, candidate, out List<Vector2Int> candidatePath, false))
                    continue;

                if (candidatePath.Count < shortestLength)
                {
                    shortestLength = candidatePath.Count;
                    restTarget = candidate;
                }
            }
        }
    }

    private Vector2Int? FindAdjacentTraversableCell(Vector2Int center, bool allowWater)
    {
        Vector2Int[] neighbors =
        {
            center + Vector2Int.right,
            center + Vector2Int.left,
            center + Vector2Int.up,
            center + Vector2Int.down
        };

        Vector2Int? best = null;
        float bestDistSqr = float.MaxValue;

        foreach (Vector2Int cell in neighbors)
        {
            if (!IsTraversable(cell, allowWater))
                continue;

            if (targetGrid.IsCellCongested(cell.x, cell.y, this))
                continue;

            Vector3 worldPos = targetGrid.GetCellCenter(cell.x, cell.y, transform.position.y);
            float distSqr = (worldPos - transform.position).sqrMagnitude;

            if (distSqr < bestDistSqr)
            {
                bestDistSqr = distSqr;
                best = cell;
            }
        }

        return best;
    }

    private void MoveToWorldPosition(Vector3 position, bool allowWater)
    {
        if (targetGrid == null)
        {
            velocity = Vector3.zero;
            return;
        }

        MoveToCell(CellAt(position), allowWater);
    }

    private void MoveToCell(Vector2Int goal, bool allowWater)
    {
        Vector2Int current = CellAt(transform.position);

        if (!IsTraversable(current, allowWater) || !IsTraversable(goal, allowWater))
        {
            velocity = Vector3.zero;
            return;
        }

        bool needsNewPath =
            pathGoal != goal ||
            path.Count == 0 ||
            pathIndex >= path.Count ||
            !IsNextStepValid(allowWater);

        if (needsNewPath)
        {
            if (Time.time < nextPathAllowedTime && pathGoal == goal)
            {
                velocity = Vector3.zero;
                return;
            }

            if (!TryBuildPath(current, goal, out List<Vector2Int> newPath, allowWater))
            {
                nextPathAllowedTime = Time.time + pathRepathInterval;
                velocity = Vector3.zero;
                return;
            }

            path.Clear();
            path.AddRange(newPath);
            pathIndex = 0;
            pathGoal = goal;
            nextPathAllowedTime = 0f;
        }

        FollowPath();
    }

    private bool IsNextStepValid(bool allowWater)
    {
        if (pathIndex < 0 || pathIndex >= path.Count)
            return false;

        Vector2Int nextCell = path[pathIndex];
        if (!IsTraversable(nextCell, allowWater))
            return false;

        bool isFinalGoal = pathIndex == path.Count - 1;
        if (!isFinalGoal && targetGrid.IsCellCongested(nextCell.x, nextCell.y, this))
            return false;

        return true;
    }

    private void FollowPath()
    {
        Vector2Int current = CellAt(transform.position);

        while (pathIndex < path.Count && path[pathIndex] == current)
        {
            pathIndex++;
        }

        if (pathIndex >= path.Count)
        {
            velocity = Vector3.zero;
            return;
        }

        Vector3 waypoint = targetGrid.GetCellCenter(
            path[pathIndex].x,
            path[pathIndex].y,
            transform.position.y);

        Vector3 toWaypoint = waypoint - transform.position;
        toWaypoint.y = 0f;

        float stopSqr = stoppingDistance * stoppingDistance;
        if (toWaypoint.sqrMagnitude <= stopSqr)
        {
            pathIndex++;
            if (pathIndex >= path.Count)
            {
                velocity = Vector3.zero;
                return;
            }

            waypoint = targetGrid.GetCellCenter(
                path[pathIndex].x,
                path[pathIndex].y,
                transform.position.y);
            toWaypoint = waypoint - transform.position;
            toWaypoint.y = 0f;
        }

        if (toWaypoint.sqrMagnitude > 0.0001f)
        {
            Vector3 dir = toWaypoint.normalized;
            velocity = dir * maxWalkSpeed;
            transform.forward = dir;
        }
        else
        {
            velocity = Vector3.zero;
        }
    }

    private bool TryBuildPath(
        Vector2Int start,
        Vector2Int goal,
        out List<Vector2Int> result,
        bool allowWater)
    {
        result = new List<Vector2Int>();

        if (targetGrid == null || !targetGrid.IsInsideGrid(goal.x, goal.y))
            return false;

        if (!IsTraversable(start, allowWater) || !IsTraversable(goal, allowWater))
            return false;

        var queue = new Queue<Vector2Int>();
        var previous = new Dictionary<Vector2Int, Vector2Int>();
        var visited = new HashSet<Vector2Int> { start };

        queue.Enqueue(start);

        Vector2Int[] directions =
        {
            Vector2Int.right,
            Vector2Int.left,
            Vector2Int.up,
            Vector2Int.down
        };

        while (queue.Count > 0)
        {
            Vector2Int current = queue.Dequeue();

            if (current == goal)
                break;

            foreach (Vector2Int direction in directions)
            {
                Vector2Int next = current + direction;

                if (visited.Contains(next))
                    continue;

                if (!IsTraversable(next, allowWater))
                    continue;

                if (targetGrid.IsCellCongested(next.x, next.y, this) && next != goal)
                    continue;

                visited.Add(next);
                previous[next] = current;
                queue.Enqueue(next);
            }
        }

        if (!visited.Contains(goal))
            return false;

        Vector2Int step = goal;
        result.Add(step);

        while (step != start)
        {
            step = previous[step];
            result.Add(step);
        }

        result.Reverse();
        return true;
    }

    private bool IsTraversable(Vector2Int cell, bool allowWater)
    {
        if (targetGrid == null || !targetGrid.IsInsideGrid(cell.x, cell.y))
            return false;

        if (aquatic)
            return IsWater(cell);

        if (allowWater)
            return IsEarth(cell) || IsWater(cell);

        return IsEarth(cell);
    }

    public virtual void FindDestination(Vector3[] targets)
    {
        if (targets == null || targets.Length == 0)
            return;

        Vector3 nearest = targets
            .OrderBy(position => (position - transform.position).sqrMagnitude)
            .First();

        MoveToWorldPosition(nearest, false);
    }

    private IEnumerable<GridEntity> QueryNearbyEntities()
    {
        if (targetGrid == null || detectionRadius <= 0f)
            return Enumerable.Empty<GridEntity>();

        Vector3 extent = new Vector3(detectionRadius, 0f, detectionRadius);

        return targetGrid.Query(
            transform.position - extent,
            transform.position + extent,
            position =>
            {
                Vector3 offset = position - transform.position;
                offset.y = 0f;
                return offset.sqrMagnitude <= detectionRadius * detectionRadius;
            });
    }

    private void TryEat(T food)
    {
        if (food == null || food.servings <= 0 || Time.time < nextEatTime)
            return;

        nextEatTime = Time.time + eatInterval;
        food.Eaten(biteSize);
        sounds.PlayEat();

        currentHunger = Mathf.Min(
            maxHunger,
            currentHunger + biteSize * food.filling);
    }
}
