using UnityEngine;
using UnityEngine.AI;

public class DroneMovement : MonoBehaviour
{
    public Transform target;
    private NavMeshAgent agent;

    void Start()
    {
        agent = GetComponent<NavMeshAgent>();
    }

    void Update()
    {
        if (target != null)
        {
            // Check for obstacles in a wider arc using multiple raycasts
            Vector3 direction = (target.position - transform.position).normalized;
            float avoidDistance = 0.5f ;
            bool obstacleDetected = false;
            Vector3 steerDir = Vector3.zero;
            float minDistance = float.MaxValue;
            Vector3 closestObstacleDir = Vector3.zero;

            // Cast rays in a fan (center, left, right, and more angles)
            for (int angle = -90; angle <= 90; angle += 15)
            {
                Vector3 rayDir = Quaternion.Euler(0, angle, 0) * direction;
                RaycastHit hit;
                if (Physics.Raycast(transform.position, rayDir, out hit, avoidDistance))
                {
                    if (hit.collider.CompareTag("Building"))
                    {
                        obstacleDetected = true;
                        if (hit.distance < minDistance)
                        {
                            minDistance = hit.distance;
                            closestObstacleDir = rayDir;
                        }
                        steerDir -= rayDir * (avoidDistance - hit.distance + 0.1f); // steer more if closer
                    }
                }
            }

            if (obstacleDetected && steerDir != Vector3.zero)
            {
                steerDir = steerDir.normalized;
                // Blend the steer direction with the original direction for smoother rerouting
                Vector3 rerouteDir = (direction + steerDir * 2.0f).normalized;
                Vector3 newTarget = transform.position + rerouteDir * 5.0f;
                agent.SetDestination(newTarget);
                // Make the drone look at the target (player)
                Vector3 lookAtPos = target.position;
                lookAtPos.y = transform.position.y; // keep current height
                transform.LookAt(lookAtPos);
                return;
            }

            // No obstacle, go to main target
            agent.SetDestination(target.position);
            // Always look at the target
            Vector3 lookAtTarget = target.position;
            lookAtTarget.y = transform.position.y;
            transform.LookAt(lookAtTarget);
        }
    }
}