using UnityEngine;

public class TaleCollisionDestroyer : MonoBehaviour
{
    private ICaudateObject _caudate;

    private void Awake()
    {
        _caudate = GetComponent<ICaudateObject>();
    }

    void OnTriggerEnter2D(Collider2D col)
    {
        RecursivePositionRepeater repeater =
            col.GetComponent<RecursivePositionRepeater>();

        if (repeater == null)
            return;

        if (_caudate != null && ReferenceEquals(_caudate.tale, repeater))
            return;

        Destroy(transform.parent.gameObject);
    }
}
