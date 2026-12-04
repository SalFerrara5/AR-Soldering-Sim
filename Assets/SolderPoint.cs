using UnityEngine;

public class SolderPoint : MonoBehaviour
{
    public SolderComponent SolderComponent;

    private Material render;
    private bool activated = false;
    void Start()
    {
        render = GetComponent<Renderer>().material;

    }

    private void OnTriggerEnter(Collider other)
    {

        if (other.gameObject.tag == "Solder" && activated == false)
        {
            render.color = Color.red;
            SolderComponent.Increment();
            activated = true;
        }
    }

    private void OnTriggerExit(Collider other)
    {
        if (other.gameObject.tag == "Solder" && activated == true)
        {
            render.color = Color.blue;
            SolderComponent.Deincrement();
            activated = false;
        }

    }

}
