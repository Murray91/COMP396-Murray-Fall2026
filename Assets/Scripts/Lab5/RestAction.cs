using System;
using Unity.Behavior;
using UnityEngine;
using UnityEngine.AI;
using Unity.Properties;
using Action = Unity.Behavior.Action;

/// <summary>
/// Drop-in replacement for the course RestAction.cs.
/// Moves the Guard to the HQ Blackboard Transform, instead of succeeding immediately.
/// Keeps the original NodeDescription ID so the existing Guard graph can resolve it.
/// </summary>
[Serializable, GeneratePropertyBag]
[NodeDescription(name: "Rest", story: "[Agent] goes to rest at [Headquarters]", category: "Action", id: "e0a6d9f1b86b41d38d3b2c206d36632a")]
public partial class RestAction : Action
{
    [SerializeReference] public BlackboardVariable<GameObject> Agent;
    [SerializeReference] public BlackboardVariable<Transform> Headquarters;

    private NavMeshAgent navAgent;

    protected override Status OnStart()
    {
        if (Agent == null || Agent.Value == null ||
            Headquarters == null || Headquarters.Value == null)
            return Status.Failure;

        navAgent = Agent.Value.GetComponent<NavMeshAgent>();
        if (navAgent == null || !navAgent.enabled || !navAgent.isOnNavMesh)
            return Status.Failure;

        navAgent.isStopped = false;
        return navAgent.SetDestination(Headquarters.Value.position)
            ? Status.Running : Status.Failure;
    }

    protected override Status OnUpdate()
    {
        if (navAgent == null || !navAgent.enabled || !navAgent.isOnNavMesh)
            return Status.Failure;

        if (navAgent.pathPending)
            return Status.Running;

        if (navAgent.pathStatus == NavMeshPathStatus.PathInvalid)
            return Status.Failure;

        if (navAgent.remainingDistance <= Mathf.Max(navAgent.stoppingDistance, 0.35f))
            return Status.Success;

        return Status.Running;
    }

    protected override void OnEnd()
    {
        if (navAgent != null && navAgent.enabled && navAgent.isOnNavMesh)
        {
            navAgent.isStopped = true;
            navAgent.ResetPath();
        }
    }
}
