using UnityEngine;

public class EnemyBullet : MonoBehaviour
{
    public float lifeTime = 6f;
    private Vector2 velocity;
    private float angularVelocity;

    // Batas Tabel Kiri agar peluru menghilang tepat di garis pemisah tabel kanan
    private const float MinX = -8.6f;
    private const float MaxX = 2.6f;
    private const float MinY = -4.6f;
    private const float MaxY = 4.6f;

    public void SetVelocity(Vector2 vel, float turnSpeedDeg = 0f)
    {
        velocity = vel;
        angularVelocity = turnSpeedDeg;
        Destroy(gameObject, lifeTime);
    }

    private void Update()
    {
        if (angularVelocity != 0f)
        {
            velocity = Quaternion.Euler(0f, 0f, angularVelocity * Time.deltaTime) * velocity;
        }

        transform.position += (Vector3)(velocity * Time.deltaTime);

        Vector3 pos = transform.position;
        if (pos.x < MinX || pos.x > MaxX || pos.y < MinY || pos.y > MaxY)
        {
            Destroy(gameObject);
        }
    }
}