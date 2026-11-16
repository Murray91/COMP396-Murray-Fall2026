using System;
using Unity.Behavior;
using UnityEngine;

/// <summary>
/// Corrected course BoolEventCondition:
/// unsubscribe the SAME delegate (the original used two different lambdas).
/// Keeps the original condition ID so Guard.asset can resolve this node.
/// </summary>
[Serializable, Unity.Properties.GeneratePropertyBag]
[Condition(name: "BoolEvent", story: "[event] received", category: "Conditions", id: "b7a58efcbe2a5096ff1bd9abd58b0562")]
public partial class BoolEventCondition : Condition
{
    [SerializeReference] public BlackboardVariable<BoolEventChannel> Event;
    private bool status;
    private BoolEventChannel subscribedChannel;

    public override bool IsTrue() => status;

    public override void OnStart()
    {
        subscribedChannel = Event != null ? Event.Value : null;
        if (subscribedChannel != null)
            subscribedChannel.OnEventRaised += OnEventRaised;
    }

    private void OnEventRaised(bool value)
    {
        status = value;
    }

    public override void OnEnd()
    {
        if (subscribedChannel != null)
            subscribedChannel.OnEventRaised -= OnEventRaised;
        subscribedChannel = null;
    }
}
