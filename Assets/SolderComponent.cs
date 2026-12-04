using Oculus.Interaction;
//using Oculus.Voice.Windows;
using UnityEngine;

public class SolderComponent : MonoBehaviour
{
    public int AmountOverlapNeeded;
    public GameObject SendActivation;
    private int AmountOverlapped = 0;

    private void Start()
    {
        SendActivation.SetActive(false);
    }
    public void Increment()
    {
        AmountOverlapped += 1;
        CheckSolderFilled();
    }

    public void Deincrement()
    {
        AmountOverlapped -= 1;
        CheckSolderFilled();
    }
    private Rigidbody rb;
    private void CheckSolderFilled()
    {
        if (AmountOverlapped > 0)
        {
            Debug.Log("Change to not grabbable");
            GetComponent<Grabbable>().enabled = false;
            rb = GetComponent<Rigidbody>();

            // Freeze all position axes (X, Y, and Z)
            rb.constraints = RigidbodyConstraints.FreezeAll;
        }
        if (AmountOverlapped >= AmountOverlapNeeded)
        {
            Activate();
        }
        else
        {
            Debug.Log("Change to grabbable");
        }
    }

    public void Activate()
    {
        // SendActivation.SendMessage("Activate", true, SendMessageOptions.DontRequireReceiver);
        SendActivation.SetActive(true);
        Debug.Log("ACTIVATE");
    }
}