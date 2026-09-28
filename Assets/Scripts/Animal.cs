using UnityEngine;
using System;
using System.Linq;
using System.Collections;
using System.Collections.Generic;
using Unity.VisualScripting;

public abstract class Animal<T> : MonoBehaviour
{
    [SerializeField] private float maxHunger;
    [SerializeField] private float maxThirst;
    [SerializeField] private float maxEnergy;
    [SerializeField] private float currentHunger;
    [SerializeField] private float currentThirst;
    [SerializeField] private float currentEnergy;
    [SerializeField] private float hungerDrainSpeed;
    [SerializeField] private float thirstDrainSpeed;
    [SerializeField] private float energyDrainSpeed;
    [SerializeField] private float maxWalkSpeed;
    Vector3 velocity;
    [SerializeField] private bool resting;
    //lista de cosas que puede comer
    //lista de lugares a descanzar?
    //algo para detectar donde se puede tomar agua?
    //algo para detectar donde puede caminar?
    //private T[] foodDestination;
    private List<Vector3> FoodPosition;
    private List<Vector3> WaterPosition;
    private List<Vector3> RestPosition;
    private Vector3 destination;
    [SerializeField] private string water = "Lake";

    List<List<Vector3>> Needs = new List<List<Vector3>>();
    List<float> Needs2 = new List<float>();
    [SerializeField] float needsTreshold;
    int neediest = 0;
    [SerializeField] int biteSize;

    void Update()
    {
        HandleNeeds();
        FindFood();
        FindWater();
        FindRest();
        Walk();
    }

    public virtual void HandleNeeds()
    {
        currentHunger -= hungerDrainSpeed * Time.deltaTime;
        currentThirst -= thirstDrainSpeed * Time.deltaTime;
        currentEnergy -= energyDrainSpeed * Time.deltaTime;

        if (currentHunger <= 0 || currentThirst <= 0 || currentEnergy <= 0)
        {
            Die();
        }
        else
        {
            Needs2.Clear();
            Needs2.Add(currentHunger);
            Needs2.Add(currentThirst);
            Needs2.Add(currentEnergy);
            Needs.Clear();
            Needs.Add(FoodPosition);
            Needs.Add(WaterPosition);
            Needs.Add(RestPosition);

            List<Vector3> firstValues = Needs
                .Where(innerList => innerList.Count > 0)
                .Select(innerList => innerList[0])
                .ToList();

            float smallestValue = Needs2.Min();

            for (int i = 1; i < Needs2.Count; i++)
            {
                if (Needs2[i] <= smallestValue)
                {
                    neediest = i;
                }
            }
            
            if (Needs2.All(value => value > needsTreshold))
            {
                Idle();
            }
            else
            {
                switch (neediest)
                {
                    case 0:
                        destination = FoodPosition[0];
                        break;
                    case 1:
                        destination = WaterPosition[0];
                        break;
                    case 2:
                        destination = RestPosition[0];
                        break;
                }
            }
        }
    }
    public virtual void FindFood()
    {
        var destinations = UnityEngine.Object.FindObjectsByType<Grass>(FindObjectsSortMode.None);
        List<Grass> destinationList = destinations.ToList();

        FoodPosition.Clear();
        foreach (Grass obj in destinationList)
        {
            if (obj != null)
            {
                FoodPosition.Add(obj.transform.position);
            }
        }
        FoodPosition.OrderBy(v => (v - transform.position).sqrMagnitude).FirstOrDefault();
    }
    public virtual void FindWater()
    {
        List<GameObject> destinationList = GetGameObjectsInLayer(water);

        WaterPosition.Clear();
        foreach (GameObject obj in destinationList)
        {
            if (obj != null)
            {
                WaterPosition.Add(obj.transform.position);
            }
        }
        WaterPosition.OrderBy(v => (v - transform.position).sqrMagnitude).FirstOrDefault();
    }
    public virtual void FindRest()
    {
        var destinations = UnityEngine.Object.FindObjectsByType<Shelter>(FindObjectsSortMode.None);
        List<Shelter> destinationList = destinations.ToList();

        RestPosition.Clear();
        foreach (Shelter obj in destinationList)
        {
            if (obj != null)
            {
                RestPosition.Add(obj.transform.position);
            }
        }
        RestPosition.OrderBy(v => (v - transform.position).sqrMagnitude).FirstOrDefault();
    }

    //idle

    public virtual void Walk()
    {
        Vector3 newDestination = new Vector3(destination.x, transform.position.y, destination.z);
        transform.LookAt(newDestination);

        velocity = Vector3.ClampMagnitude(velocity + newDestination, maxWalkSpeed);
        transform.forward = velocity;
    }

    public virtual void FindDestination(Vector3[] targets)
    {
        List<Vector3> destinationList = targets.ToList();

        destinationList.OrderBy(v => (v - transform.position).sqrMagnitude).FirstOrDefault();
    }

    public virtual void Idle()
    {
        neediest = 3;

        float randomX = UnityEngine.Random.Range(-10f, 10f);
        float randomZ = UnityEngine.Random.Range(-10f, 10f);

        destination = new Vector3(randomX, 0, randomZ);
    }
    
    public virtual void Die()
    {
        Destroy(gameObject);
    }

    List<GameObject> GetGameObjectsInLayer(string name)
    {
        int layerIndex = LayerMask.NameToLayer(name);


        return UnityEngine.Object.FindObjectsByType<GameObject>(FindObjectsSortMode.None)
                     .Where(go => go.layer == layerIndex)
                     .ToList();
    }

    private void OnTriggerEnter(Collider other)
    {
        switch (neediest)
        {
            case 0:
                Food food = other.GetComponent<Food>();
                if (food != null)
                {
                    food.servings -= biteSize;
                    currentHunger += biteSize * food.filling;
                }
                break;
            case 1:
                Food water = other.GetComponent<Food>();
                if (water != null)
                {
                    water.servings -= biteSize;
                    currentHunger += biteSize * water.filling;
                }
                
                break;
            case 2:
                Shelter bed = other.GetComponent<Shelter>();
                if (bed != null)
                {
                    resting = true;
                }
                
                break;
            case 3:

                break;
        }
    }
}
