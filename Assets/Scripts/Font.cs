using UnityEngine;
using System.Collections;

public class Font : Food
{
    [SerializeField] private GameObject full;
    [SerializeField] private GameObject drank;
    [SerializeField] private float flowTime;
    public bool slurped = false;

    public override void Spent()
    {
        slurped = true;
        full.SetActive(false);
        drank.SetActive(true);

        StartCoroutine(Refill());
    }

    IEnumerator Refill()
    {
        yield return new WaitForSeconds(flowTime);

        full.SetActive(true);
        drank.SetActive(false);
        slurped = false;
    }
}
