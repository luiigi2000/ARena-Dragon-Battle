using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Dragon boss. Circles out in front of the players, flies in, hovers and breathes fire at them,
/// then flies away again. All distances are in meters, relative to the Player transform.
/// </summary>
public class DragonBossAI : MonoBehaviour
{
    [Header("References")]
    public Animator animator;
    [Tooltip("What the dragon attacks (the players' position).")]
    public Transform player;
    [Tooltip("Optional: the spot the dragon comes from. Empty = the way the player faced at the start.")]
    public Transform approachOrigin;
    [Tooltip("Optional: a head bone to turn toward the player while attacking.")]
    public Transform headAim;
    public float headAimSpeed = 180f;
    public Vector3 headAimOffset = Vector3.zero;
    [Tooltip("Particle system at the dragon's mouth. Its position is where the fire starts.")]
    public ParticleSystem fireEffect;

    // These settings were renamed on 2026-12-02 so old values saved in the scene (300 m away,
    // 400 m/s) no longer override them.

    [Header("Size")]
    [Tooltip("Wingspan in meters. The dragon is scaled to this at start. 0 = keep the scale it has in the scene.")]
    public float wingspan = 50f;

    [Tooltip("The dragon's centre never comes closer to the player than this (meters). " +
             "Raised automatically to half the wingspan + 15 m so the wingtips stay clear.")]
    public float minDistanceFromPlayer = 35f;

    [Header("Flight")]
    public float cruiseHeight = 25f;
    public float cruiseSpeed = 20f;
    [Tooltip("How far out in front of the player the dragon circles between attacks.")]
    public float circleDistance = 140f;
    public float circleRadius = 40f;
    public float acceleration = 12f;
    public float turnRate = 50f;

    [Header("Attack")]
    [Tooltip("Where the attack run starts, out in front of the player.")]
    public float runStartDistance = 150f;
    [Tooltip("How far from the player the dragon hovers to breathe fire. Never inside its personal space.")]
    public float hoverDistance = 90f;
    [Tooltip("How high above the player it hovers while breathing fire. Keep it low: looking up more than ~18 degrees opens the VITURE menu if it is enabled.")]
    public float hoverHeight = 15f;
    public float swoopSpeed = 20f;
    public float attackCooldown = 8f;
    public float firstAttackDelay = 3f;
    public float fireAttackDuration = 3f;
    public float retreatTo = 140f;
    public float fireAimTolerance = 15f;

    [Header("Animation (exact Animator state names)")]
    public string flyStateName = "Fly Forward";
    public string fireStateName = "Fly Flame Attack";
    public string deathStateName = "Die";
    public float animationBlendSeconds = 0.25f;
    [Tooltip("Seconds from the start of the fire animation until the flames come out (the mouth opening).")]
    public float fireWindupSeconds = 0.6f;

    [Header("Fire Damage")]
    [Tooltip("Health that the fire damages. Empty = use (or create) a Damageable on the player.")]
    public Damageable team;
    public float fireDamagePerSecond = 15f;
    public float shieldDamagePerSecond = 45f;

    [Header("Events")]
    public UnityEvent onFireStart;
    public UnityEvent onFireEnd;

    private enum DragonState { Patrol, Flank, Approach, Swoop, Attack, Retreat }

    // Navigation tuning
    private const float HoverArrivalDistance = 2.5f;
    private const float MaxDiveAngle = 35f;
    private const float MinPatrolLeg = 25f;
    private const float MaxLegSeconds = 25f;
    private const float MaxPitch = 55f;
    private const float StopDistance = 0.25f;
    private const float MinHeadingDistance = 0.5f;
    private const float ArriveBrakeFactor = 0.7f;
    private const float ArriveTurnFactor = 0.4f;
    private const float PitchTurnFactor = 0.5f;
    private const float FireReadyDistance = 5f;
    private const float LegTimeMargin = 1.5f;
    private const float MaxMouthReach = 80f;

    // Health and death
    private const float DragonMaxHealth = 200f;
    private const float TeamMaxHealth = 100f;
    private const float FallAcceleration = 25f;
    private const float GroundSearchRange = 2000f;

    private DragonState state = DragonState.Patrol;

    private Vector3 homePosition;
    private Vector3 targetPosition;
    private Vector3 velocity;
    private float heading;
    private float pitch;
    private float speedNow;

    private Vector3 frontDir = Vector3.forward;
    private bool hasFrontDir;

    private float nextAttackTime;
    private float attackTimer;
    private float stateStartTime;
    private float legStartTime;
    private float legTimeLimit = MaxLegSeconds;

    private bool breathingFire;
    private bool flamesOn;
    private float windupLeft;
    private float mouthReach;
    private float personalSpace;

    private Damageable health;
    private bool dead;
    private float fallSpeed;
    private float groundY;

    // ---------------------------------------------------------
    // LIFECYCLE
    // ---------------------------------------------------------

    void Start()
    {
        if (animator == null)
            animator = GetComponentInChildren<Animator>();

        if (animator != null)
        {
            animator.applyRootMotion = false;
            CheckStateExists(flyStateName);
            CheckStateExists(fireStateName);
            CheckStateExists(deathStateName);
        }

        ApplyWingspan();
        SetUpHealth();

        if (player != null)
            EnsureTeamHealth();
        else
            Debug.LogError("[Dragon] Player is not assigned, so the dragon will not attack.", this);

        // The mouth doesn't move relative to the body, so work its reach out once.
        mouthReach = ComputeMouthReach();

        // Keep a big dragon well clear of the players: at least one wingspan plus a margin.
        personalSpace = Mathf.Max(minDistanceFromPlayer, wingspan * 0.5f + 15f);

        homePosition = transform.position;
        heading = transform.eulerAngles.y;
        nextAttackTime = Time.time + firstAttackDelay;

        SetFire(false);
        PlayState(flyStateName);

        UpdateFrontDirection();
        PickNewPatrolTarget();
    }

    void OnDestroy()
    {
        if (health != null)
            health.onDied.RemoveListener(OnDied);
    }

    void Update()
    {
        if (dead)
        {
            Fall();
            return;
        }

        if (player == null)
            return;

        UpdateFrontDirection();

        switch (state)
        {
            case DragonState.Patrol:   UpdatePatrol();   break;
            case DragonState.Flank:    UpdateFlank();    break;
            case DragonState.Approach: UpdateApproach(); break;
            case DragonState.Swoop:    UpdateSwoop();    break;
            case DragonState.Attack:   UpdateAttack();   break;
            case DragonState.Retreat:  UpdateRetreat();  break;
        }
    }

    // ---------------------------------------------------------
    // STATES
    // ---------------------------------------------------------

    void SetState(DragonState newState)
    {
        state = newState;
        stateStartTime = Time.time;

        // Long legs (such as flying in from far away) get more time than the default.
        float legDistance = Vector3.Distance(transform.position, targetPosition);
        legTimeLimit = Mathf.Max(MaxLegSeconds, LegTimeMargin * legDistance / Mathf.Max(cruiseSpeed, 1f));
    }

    void UpdatePatrol()
    {
        MoveTowardsTarget(cruiseSpeed);

        bool reachedTarget = Vector3.Distance(transform.position, targetPosition) < FlyThroughRadius;

        if (reachedTarget || Time.time - legStartTime > MaxLegSeconds)
            PickNewPatrolTarget();

        if (Time.time >= nextAttackTime)
            BeginApproach();
    }

    void UpdateFlank()
    {
        MoveTowardsTarget(cruiseSpeed);

        if (Arrived(FlyThroughRadius))
            BeginApproachRun();
    }

    void UpdateApproach()
    {
        MoveTowardsTarget(cruiseSpeed);

        if (Arrived(FlyThroughRadius))
            BeginSwoop();
    }

    void UpdateSwoop()
    {
        MoveTowardsTarget(swoopSpeed, true);
        AimHeadAtPlayer();

        if (Arrived(HoverArrivalDistance))
        {
            attackTimer = fireAttackDuration;
            SetState(DragonState.Attack);
        }
    }

    void UpdateAttack()
    {
        Steer(swoopSpeed, true);
        FacePlayer();
        AimHeadAtPlayer();

        if (!breathingFire)
        {
            // Only breathe fire once the dragon has stopped at its hover point and faces the player.
            if (AtHoverPoint() && AimAngleToPlayer() <= fireAimTolerance)
                StartFire();
            else if (Time.time - stateStartTime > legTimeLimit)
                BeginRetreat();

            return;
        }

        // The animation starts first; the flames come out when the mouth opens.
        if (!flamesOn)
        {
            windupLeft -= Time.deltaTime;

            if (windupLeft <= 0f)
            {
                flamesOn = true;
                SetFire(true);
                onFireStart?.Invoke();
            }

            return;
        }

        ApplyFireDamage(Time.deltaTime);

        attackTimer -= Time.deltaTime;

        if (attackTimer <= 0f)
            BeginRetreat();
    }

    void UpdateRetreat()
    {
        MoveTowardsTarget(cruiseSpeed);

        if (Arrived(FlyThroughRadius))
        {
            PickNewPatrolTarget();
            SetState(DragonState.Patrol);
        }
    }

    float FlyThroughRadius
    {
        get { return Mathf.Max(8f, 1.3f * cruiseSpeed / (Mathf.Max(turnRate, 1f) * Mathf.Deg2Rad)); }
    }

    bool Arrived(float radius)
    {
        return Vector3.Distance(transform.position, targetPosition) < radius ||
               Time.time - stateStartTime > legTimeLimit;
    }

    // ---------------------------------------------------------
    // PATROL AND ATTACK ROUTE
    // ---------------------------------------------------------

    Vector3 ComputeFrontDirection()
    {
        Vector3 dir = approachOrigin != null ? approachOrigin.position - player.position : player.forward;
        dir.y = 0f;
        return dir.sqrMagnitude < 0.01f ? Vector3.forward : dir.normalized;
    }

    void UpdateFrontDirection()
    {
        // Without an approach origin, the direction is locked on the first frame.
        if (player == null || (hasFrontDir && approachOrigin == null))
            return;

        frontDir = ComputeFrontDirection();
        hasFrontDir = true;
    }

    // How far the mouth sits ahead of the dragon's pivot. The hover point is pushed back by
    // this much so the mouth, not the pivot, ends up hoverDistance from the player.
    float ComputeMouthReach()
    {
        if (fireEffect == null)
            return 0f;

        Vector3 local = transform.InverseTransformPoint(fireEffect.transform.position);
        return Mathf.Clamp(local.z * transform.lossyScale.z, 0f, MaxMouthReach);
    }

    // True when the dragon is on the far side of the player from where it attacks.
    bool IsBehindPlayer()
    {
        Vector3 offset = transform.position - player.position;
        offset.y = 0f;
        return Vector3.Dot(offset, frontDir) < 0f;
    }

    // A point out to the side of the player, on the side the dragon is already on.
    Vector3 FlankPoint()
    {
        Vector3 offset = transform.position - player.position;
        offset.y = 0f;

        Vector3 side = Vector3.Cross(Vector3.up, frontDir);
        if (Vector3.Dot(offset, side) < 0f)
            side = -side;

        float distance = Mathf.Max(runStartDistance, HoverFlatDistance);
        return player.position + side * distance + Vector3.up * cruiseHeight;
    }

    void BeginApproach()
    {
        if (IsBehindPlayer())
        {
            targetPosition = FlankPoint();
            SetState(DragonState.Flank);
            return;
        }

        BeginApproachRun();
    }

    void BeginApproachRun()
    {
        float diveRun = Mathf.Max(0f, cruiseHeight - hoverHeight) / Mathf.Tan(MaxDiveAngle * Mathf.Deg2Rad);
        float startDistance = Mathf.Max(runStartDistance, HoverFlatDistance + diveRun);

        targetPosition = player.position + frontDir * startDistance + Vector3.up * cruiseHeight;
        SetState(DragonState.Approach);
    }

    void BeginSwoop()
    {
        // Stay on the side of the player the dragon is already on.
        Vector3 approachDirection = transform.position - player.position;
        approachDirection.y = 0f;

        if (approachDirection.sqrMagnitude < 0.01f)
            approachDirection = -frontDir;

        frontDir = approachDirection.normalized;

        targetPosition = player.position + frontDir * HoverFlatDistance + Vector3.up * hoverHeight;
        SetState(DragonState.Swoop);
    }

    // Flat distance from the player to the hover point, never inside the dragon's personal space.
    float HoverFlatDistance
    {
        get
        {
            float flat = hoverDistance + mouthReach;
            float minFlat = Mathf.Sqrt(Mathf.Max(0f, personalSpace * personalSpace - hoverHeight * hoverHeight));
            return Mathf.Max(flat, minFlat);
        }
    }

    bool AtHoverPoint()
    {
        return Vector3.Distance(transform.position, targetPosition) < FireReadyDistance;
    }

    void BeginRetreat()
    {
        StopFire();

        Vector3 away = transform.position - player.position;
        away.y = 0f;
        away = away.sqrMagnitude < 0.01f ? frontDir : away.normalized;

        targetPosition = player.position + away * Mathf.Max(retreatTo, personalSpace) + Vector3.up * cruiseHeight;
        nextAttackTime = Time.time + attackCooldown;

        SetState(DragonState.Retreat);
    }

    void PickNewPatrolTarget()
    {
        Vector3 center = player != null
            ? player.position + frontDir * circleDistance + Vector3.up * cruiseHeight
            : homePosition;

        for (int i = 0; i < 8; i++)
        {
            targetPosition = center + new Vector3(
                Random.Range(-circleRadius, circleRadius), 0f, Random.Range(-circleRadius, circleRadius));

            if ((targetPosition - transform.position).sqrMagnitude > MinPatrolLeg * MinPatrolLeg)
                break;
        }

        legStartTime = Time.time;
    }

    // ---------------------------------------------------------
    // HEALTH AND FIRE DAMAGE
    // ---------------------------------------------------------

    void SetUpHealth()
    {
        health = GetComponent<Damageable>();

        if (health == null)
        {
            health = gameObject.AddComponent<Damageable>();
            health.Configure("Dragon", DragonMaxHealth, true, Damageable.BarPosition.TopCenter);
        }

        health.onDied.AddListener(OnDied);
    }

    // The health the fire damages: the one assigned, else one on the player, else a new one.
    void EnsureTeamHealth()
    {
        if (team != null || player == null)
            return;

        team = player.GetComponentInParent<Damageable>();

        if (team == health)
            team = null;

        if (team == null)
        {
            team = player.gameObject.AddComponent<Damageable>();
            team.Configure("Team", TeamMaxHealth, false, Damageable.BarPosition.BottomLeft);
        }

        // Health bar, hurt flash and "YOU DIED" that show on the glasses.
        if (team.GetComponent<PlayerHealthFx>() == null)
            team.gameObject.AddComponent<PlayerHealthFx>();
    }

    Vector3 FireOrigin
    {
        get { return fireEffect != null ? fireEffect.transform.position : transform.position; }
    }

    void ApplyFireDamage(float deltaTime)
    {
        if (team == null)
            return;

        ForceFieldShield blocker = FindBlockingShield(FireOrigin, player.position);

        if (blocker != null)
            blocker.TakeDamage(shieldDamagePerSecond * deltaTime);
        else
            team.TakeDamage(fireDamagePerSecond * deltaTime);
    }

    // Returns the closest raised shield between the fire and the target, if any.
    ForceFieldShield FindBlockingShield(Vector3 from, Vector3 to)
    {
        ForceFieldShield nearest = null;
        float nearestDistance = float.MaxValue;

        for (int i = 0; i < ForceFieldShield.All.Count; i++)
        {
            ForceFieldShield shield = ForceFieldShield.All[i];
            float distance;

            if (shield != null && shield.Intercepts(from, to, out distance) && distance < nearestDistance)
            {
                nearest = shield;
                nearestDistance = distance;
            }
        }

        return nearest;
    }

    // ---------------------------------------------------------
    // DEATH
    // ---------------------------------------------------------

    void OnDied()
    {
        if (dead)
            return;

        dead = true;
        StopFire();
        velocity = Vector3.zero;
        speedNow = 0f;
        groundY = FindGroundY();
        PlayState(deathStateName);
    }

    void Fall()
    {
        fallSpeed += FallAcceleration * Time.deltaTime;

        Vector3 p = transform.position;
        p.y = Mathf.Max(groundY, p.y - fallSpeed * Time.deltaTime);
        transform.position = p;
    }

    float FindGroundY()
    {
        RaycastHit[] hits = Physics.RaycastAll(transform.position, Vector3.down, GroundSearchRange,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);

        float bestDistance = float.MaxValue;
        float height = 0f;

        foreach (RaycastHit hit in hits)
        {
            // Ignore the dragon's own colliders.
            if (hit.collider.transform.IsChildOf(transform))
                continue;

            if (hit.distance < bestDistance)
            {
                bestDistance = hit.distance;
                height = hit.point.y;
            }
        }

        if (bestDistance < float.MaxValue)
            return height;

        return (player != null ? player.position.y : homePosition.y) - 1.5f;
    }

    // ---------------------------------------------------------
    // ANIMATION AND FIRE
    // ---------------------------------------------------------

    void PlayState(string stateName)
    {
        if (animator != null && !string.IsNullOrEmpty(stateName))
            animator.CrossFadeInFixedTime(stateName, animationBlendSeconds);
    }

    void StartFire()
    {
        breathingFire = true;
        flamesOn = false;
        windupLeft = fireWindupSeconds;
        attackTimer = fireAttackDuration;

        // Play the fire animation from its first frame.
        if (animator != null && !string.IsNullOrEmpty(fireStateName))
            animator.CrossFadeInFixedTime(fireStateName, animationBlendSeconds, 0, 0f);
    }

    void StopFire()
    {
        if (!breathingFire)
            return;

        breathingFire = false;

        if (flamesOn)
        {
            flamesOn = false;
            SetFire(false);
            onFireEnd?.Invoke();
        }

        // Go back to flying. Without this the dragon stays in its fire animation.
        if (!dead)
            PlayState(flyStateName);
    }

    void CheckStateExists(string stateName)
    {
        if (!string.IsNullOrEmpty(stateName) && !animator.HasState(0, Animator.StringToHash(stateName)))
            Debug.LogWarning("[Dragon] The Animator has no state called '" + stateName + "'. Check the state names on DragonBossAI.", this);
    }

    // Scales the dragon so its wingspan (measured from its meshes) matches the Wingspan setting.
    void ApplyWingspan()
    {
        if (wingspan <= 0f)
            return;

        Bounds bounds = new Bounds();
        bool found = false;

        foreach (Renderer r in GetComponentsInChildren<Renderer>())
        {
            if (!(r is SkinnedMeshRenderer) && !(r is MeshRenderer))
                continue;

            if (found)
                bounds.Encapsulate(r.bounds);
            else
                bounds = r.bounds;

            found = true;
        }

        float current = Mathf.Max(bounds.size.x, bounds.size.z);

        if (!found || current < 0.01f)
            return;

        transform.localScale *= wingspan / current;
        Debug.Log("[Dragon] Scaled from a " + current.ToString("0") + " m to a " + wingspan.ToString("0") + " m wingspan.", this);
    }

    void SetFire(bool on)
    {
        if (fireEffect == null || !fireEffect.gameObject.activeInHierarchy)
            return;

        if (on)
            fireEffect.Play();
        else
            fireEffect.Stop(true, ParticleSystemStopBehavior.StopEmitting);
    }

    // ---------------------------------------------------------
    // MOVEMENT
    // ---------------------------------------------------------

    void MoveTowardsTarget(float speed, bool arrive = false)
    {
        Steer(speed, arrive);

        Vector3 direction = velocity.sqrMagnitude > 1f ? velocity : targetPosition - transform.position;
        TurnTowards(direction);
    }

    void Steer(float speed, bool arrive)
    {
        Vector3 toTarget = targetPosition - transform.position;
        float distance = toTarget.magnitude;

        float desiredSpeed = arrive ? ArriveSpeed(speed, distance) : speed;

        if (distance > StopDistance)
            SteerHeadingAndPitch(toTarget);

        speedNow = Mathf.MoveTowards(speedNow, desiredSpeed, acceleration * Time.deltaTime);

        float yaw = heading * Mathf.Deg2Rad;
        float tilt = pitch * Mathf.Deg2Rad;

        velocity = new Vector3(
            Mathf.Sin(yaw) * Mathf.Cos(tilt),
            Mathf.Sin(tilt),
            Mathf.Cos(yaw) * Mathf.Cos(tilt)) * speedNow;

        Vector3 movement = velocity * Time.deltaTime;

        // Don't step past the hover point.
        if (arrive && distance > 0f && movement.magnitude >= distance)
        {
            transform.position = targetPosition;
            speedNow = 0f;
            velocity = Vector3.zero;
            return;
        }

        transform.position += movement;
        KeepOutOfPersonalSpace();
    }

    // Hard limit: whatever the route says, never let the dragon's centre inside personalSpace.
    void KeepOutOfPersonalSpace()
    {
        if (player == null || personalSpace <= 0f)
            return;

        Vector3 fromPlayer = transform.position - player.position;
        float distance = fromPlayer.magnitude;

        if (distance >= personalSpace)
            return;

        Vector3 outward = distance > 0.01f ? fromPlayer / distance : (frontDir + Vector3.up).normalized;
        transform.position = player.position + outward * personalSpace;
    }

    // Slows the dragon down as it nears a hover point.
    float ArriveSpeed(float maxSpeed, float distance)
    {
        if (distance < StopDistance)
            return 0f;

        float brakeSpeed = Mathf.Sqrt(2f * acceleration * ArriveBrakeFactor * distance);
        float turnLimitedSpeed = ArriveTurnFactor * turnRate * Mathf.Deg2Rad * distance;

        return Mathf.Min(maxSpeed, Mathf.Min(brakeSpeed, turnLimitedSpeed));
    }

    void SteerHeadingAndPitch(Vector3 toTarget)
    {
        float flatDistance = new Vector2(toTarget.x, toTarget.z).magnitude;

        if (flatDistance > MinHeadingDistance)
        {
            float desiredHeading = Mathf.Atan2(toTarget.x, toTarget.z) * Mathf.Rad2Deg;
            heading = Mathf.MoveTowardsAngle(heading, desiredHeading, turnRate * Time.deltaTime);
        }

        float desiredPitch = Mathf.Clamp(Mathf.Atan2(toTarget.y, flatDistance) * Mathf.Rad2Deg, -MaxPitch, MaxPitch);
        pitch = Mathf.MoveTowards(pitch, desiredPitch, turnRate * PitchTurnFactor * Time.deltaTime);
    }

    // ---------------------------------------------------------
    // AIMING
    // ---------------------------------------------------------

    void AimHeadAtPlayer()
    {
        if (headAim == null)
            return;

        Vector3 direction = player.position - headAim.position;

        if (direction.sqrMagnitude < 0.001f)
            return;

        Quaternion targetRotation = Quaternion.LookRotation(direction, Vector3.up) * Quaternion.Euler(headAimOffset);
        headAim.rotation = Quaternion.RotateTowards(headAim.rotation, targetRotation, headAimSpeed * Time.deltaTime);
    }

    void FacePlayer()
    {
        TurnTowards(player.position - transform.position);
    }

    void TurnTowards(Vector3 direction)
    {
        if (direction.sqrMagnitude < 0.01f)
            return;

        transform.rotation = Quaternion.RotateTowards(
            transform.rotation, Quaternion.LookRotation(direction), turnRate * Time.deltaTime);
    }

    float AimAngleToPlayer()
    {
        return Vector3.Angle(transform.forward, player.position - transform.position);
    }

#if UNITY_EDITOR
    // Scene view only: where the dragon hovers to breathe fire (red) and its patrol area (green).
    void OnDrawGizmosSelected()
    {
        if (player == null)
            return;

        Vector3 front = hasFrontDir ? frontDir : ComputeFrontDirection();

        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(player.position + front * hoverDistance + Vector3.up * hoverHeight, 2f);

        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(player.position, Mathf.Max(minDistanceFromPlayer, wingspan * 0.5f + 15f));

        Gizmos.color = Color.green;
        Gizmos.DrawWireSphere(player.position + front * circleDistance + Vector3.up * cruiseHeight, circleRadius);
    }
#endif
}
