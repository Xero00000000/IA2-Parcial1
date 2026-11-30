using UnityEngine;
using System.Collections;

public class Grass : Food
{
    [SerializeField] private GameObject grown;
    [SerializeField] private GameObject eaten;
    [SerializeField] private float growthTime;
    public bool nommed = false;
    private int maxServings;

    protected override void Awake()
    {
        base.Awake();
        maxServings = servings;
        grown.SetActive(true);
        eaten.SetActive(false);
    }

    public override void Spent()
    {
        nommed = true;
        grown.SetActive(false);
        eaten.SetActive(true);

        StartCoroutine(Regrow());
    }

    IEnumerator Regrow()
    {
        yield return new WaitForSeconds(growthTime);
        
        grown.SetActive(true);
        eaten.SetActive(false);
        servings = maxServings;
        nommed = false;
    }
}
