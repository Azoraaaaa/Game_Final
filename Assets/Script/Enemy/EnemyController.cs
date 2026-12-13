using UnityEngine;
using UnityEngine.AI;
using System.Collections;

public class EnemyController : MonoBehaviour
{
    public float moveSpeed;
    //private Rigidbody theRB;
    private bool chasing;
    public float distanceToChase = 10f, distanceToLose = 15f, distanceToStop = 2f;
    private Vector3 targetPoint, startPoint;
    private NavMeshAgent agent;
    private bool CanNavigate => agent != null && agent.isActiveAndEnabled && agent.isOnNavMesh;

    public float keepChasingTime = 5f;
    private float chaseCounter;

    public Animator anim;
    [SerializeField] private bool requireClearSight;
    [SerializeField] private bool startAgentWithScene;

    private bool isDead = false;
    public bool isAttacking = false;
    private bool hitPlayer;

    [Header("Optional Patrol Settings")]
    public bool enablePatrol = false;
    public Transform patrolPointA;
    public Transform patrolPointB;
    private Transform currentPatrolTarget;
    public float patrolPauseTime = 2f;
    private float patrolPauseCounter;

    // 移除静态实例，因为每个Enemy应该有自己的控制器
    // public static EnemyController instance;

    private void Awake()
    {
        // instance = this; // 移除这行
        //theRB = GetComponent<Rigidbody>();
        startPoint = transform.position;
        agent = GetComponent<NavMeshAgent>();
    }
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        // Standalone scene loads can register agents before the surface's OnEnable.
        // Only opt-in prefabs start their agent here. The stationary shipwreck guard stays off.
        if (startAgentWithScene && agent) agent.enabled = true;
        if (CanNavigate && enablePatrol && patrolPointA != null && patrolPointB != null)
        {
            currentPatrolTarget = patrolPointA;
            GoToPatrolPoint(currentPatrolTarget);
        }
    }

    // Update is called once per frame
    void Update()
    {
        if (isDead || PlayerController.instance == null || Time.timeScale <= 0f) return;

        targetPoint = PlayerController.instance.transform.position;
        // The shipwreck guard stands outside the baked NavMesh.
        if (!CanNavigate)
        {
            if (Vector3.Distance(transform.position, targetPoint) <= distanceToStop)
            {
                targetPoint.y = transform.position.y;
                TryAttack();
            }
            return;
        }
        // The camp is above the sea cave. Its baked paths also predate the wooden palisade.
        bool visible = true;
        if (requireClearSight)
        {
            float range = chasing ? distanceToLose : distanceToChase;
            visible = (targetPoint - transform.position).sqrMagnitude <= range * range &&
                !Physics.Linecast(transform.position, targetPoint + Vector3.up * 0.9f,
                    PlayerController.instance.surfaceLayer, QueryTriggerInteraction.Ignore);
            if (chasing && !visible)
            {
                chasing = false;
                agent.ResetPath();
                chaseCounter = keepChasingTime;
            }
        }
        targetPoint.y = transform.position.y;

        if (!chasing) //he is not chasing player
        {
            //anim.SetBool("isRunning", false);

            if (visible && Vector3.Distance(transform.position, targetPoint) < distanceToChase)
            {
                chasing = true;
                anim.SetBool("isRunning", true);
            }

            if (chaseCounter > 0)
            {
                chaseCounter -= Time.deltaTime; //count down

                if (chaseCounter <= 0)
                {
                    agent.destination = startPoint;
                }
            }


            if (enablePatrol && patrolPointA != null && patrolPointB != null && chaseCounter <= 0)
            {
                anim.SetBool("isRunning", true);

                if (!agent.pathPending && agent.remainingDistance < 0.5f)
                {
                    patrolPauseCounter += Time.deltaTime;
                    if (patrolPauseCounter >= patrolPauseTime)
                    {
                        currentPatrolTarget = (currentPatrolTarget == patrolPointA) ? patrolPointB : patrolPointA;
                        GoToPatrolPoint(currentPatrolTarget);
                        patrolPauseCounter = 0f;
                    }
                }
            }
            else
            {
                anim.SetBool("isRunning", false);
            }


        }
        else //he is chasing player
        {
            //transform.LookAt(targetPoint);

            //theRB.linearVelocity = transform.forward * moveSpeed;

            if (Vector3.Distance(transform.position, targetPoint) > distanceToStop) //more than 2m distance
            {
                agent.destination = targetPoint; //chasing the player

                anim.SetBool("isRunning", true);
            }
            else
            {
                //he will stop here 2m distance
                agent.destination = transform.position;
                anim.SetBool("isRunning", false);

                TryAttack();
            }


            if (Vector3.Distance(transform.position, targetPoint) > distanceToLose)
            {
                chasing = false;

                agent.destination = transform.position; //stop him at his own position    
                                                        //agent.destination = startPoint;
                chaseCounter = keepChasingTime;

                anim.SetBool("isRunning", false);
            }
        }


    }

    void GoToPatrolPoint(Transform point)
    {
        agent.SetDestination(point.position);
    }

    private void TryAttack()
    {
        if (isAttacking) return;
        // The agent stops steering inside melee distance. Turn before the swing,
        // then keep its direction fixed so the player can dodge to the side.
        Vector3 facing = targetPoint - transform.position;
        if (facing.sqrMagnitude > .001f)
        {
            var rotation = Quaternion.LookRotation(facing);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, rotation, 540f * Time.deltaTime);
            if (Quaternion.Angle(transform.rotation, rotation) > 12f) return;
        }
        hitPlayer = false;
        isAttacking = true;
        anim.SetTrigger("Attack");
        StartCoroutine(AttackCooldown());
    }

    // Left and right hand triggers belong to the same attack.
    internal void HitPlayer(float damage)
    {
        var health = PlayerHealthSystem.instance;
        if (isDead || !isAttacking || hitPlayer || health == null) return;
        hitPlayer = true;
        health.TakeDamage(damage);
    }

    IEnumerator AttackCooldown()
    {
        yield return new WaitForSeconds(1.5f); 
        isAttacking = false;
    }

    public void Die()
    {
        if (isDead) return;
        if (TryGetComponent<EnemyHealthController>(out var health))
        {
            health.TakeDamage(health.maxHealth);
            return;
        }
        StopCombat();
        anim.SetBool("isDead", true);
        Destroy(gameObject, 5f);
    }

    internal void StopCombat()
    {
        isDead = true;
        chasing = false;
        isAttacking = false;
        if (CanNavigate) agent.isStopped = true;
        if (TryGetComponent<CapsuleCollider>(out var body)) body.enabled = false;
        anim.SetBool("isRunning", false);
        anim.ResetTrigger("Attack");
    }
}
