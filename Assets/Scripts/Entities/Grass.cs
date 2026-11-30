using UnityEngine;
using System.Collections;

public class Grass : Food
{
    [SerializeField] private GameObject grown;
    [SerializeField] private GameObject eaten;
    [SerializeField] private float growthTime;
    public bool nommed = false;

    public void Awake()
    {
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
        nommed = false;
    }
}
