using UnityEngine;

public class EatPositionChanger : MonoBehaviour, IEatDestroyer
{
    [SerializeField]
    private Transform leftUpBound;

    [SerializeField]
    private Transform rightDownBound;

    public void Destroy()
    {
        GeneratePosition();
    }

    private const int tryCounts = 1000;

    private void GeneratePosition()
    {
        int xMin = Mathf.RoundToInt(Mathf.Min(leftUpBound.position.x, rightDownBound.position.x));
        int xMax = Mathf.RoundToInt(Mathf.Max(leftUpBound.position.x, rightDownBound.position.x));
        int yMin = Mathf.RoundToInt(Mathf.Min(leftUpBound.position.y, rightDownBound.position.y));
        int yMax = Mathf.RoundToInt(Mathf.Max(leftUpBound.position.y, rightDownBound.position.y));

        for (int i = 0; i < tryCounts; i++)
        {
            var newPos = new Vector3(Random.Range(xMin, xMax), Random.Range(yMin, yMax), transform.position.z);

            if (!IsValidPosition(newPos))
                continue;

            transform.position = newPos;
            break;
        }
    }

    private bool IsValidPosition(Vector3 pos)
    {
        foreach (var hit in Physics2D.OverlapBoxAll(pos, Vector2.one * 0.5f, 0f))
            if (hit.transform != transform)
                return false;

        return true;
    }
}

public interface IEatDestroyer
{
    void Destroy();
}
