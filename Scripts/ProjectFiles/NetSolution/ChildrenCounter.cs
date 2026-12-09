#region Using directives
using System;
using System.Linq;
using CoreBase = FTOptix.CoreBase;
using FTOptix.HMIProject;
using UAManagedCore;
using FTOptix.NetLogic;
#endregion

public class ChildrenCounter : BaseNetLogic
{
    public override void Start()
    {
        var nodePointerVariable = LogicObject.GetVariable("Node");
        if (nodePointerVariable == null)
        {
            Log.Error("ChildrenCounter", "Missing Node variable on ChildrenCounter");
            return;
        }

        var nodePointerValue = (NodeId)nodePointerVariable.Value;
        if (nodePointerValue == null || nodePointerValue == NodeId.Empty)
        {
            Log.Warning("ChildrenCounter", "Node variable not set");
            return;
        }

        var countVariable = LogicObject.GetVariable("Count");
        if (countVariable == null)
        {
            Log.Error("ChildrenCounter", "Missing variable Count on ChildrenCounter");
            return;
        }

        var resolvedResult = InformationModel.Get(nodePointerValue);
        countVariable.Value = resolvedResult.Children.Count;

        if (referencesEventRegistration != null)
        {
            referencesEventRegistration.Dispose();
            referencesEventRegistration = null;
        }

        referencesObserver = new ReferencesObserver(resolvedResult, countVariable);
        referencesObserver.Initialize();

        referencesEventRegistration = resolvedResult.RegisterEventObserver(
            referencesObserver, EventType.ForwardReferenceAdded | EventType.ForwardReferenceRemoved);
    }

    public override void Stop()
    {
        if (referencesEventRegistration != null)
            referencesEventRegistration.Dispose();

        referencesEventRegistration = null;
        referencesObserver = null;
    }

    private class ReferencesObserver : IReferenceObserver
    {
        /// <summary>
        /// Initializes the observer with the specified node and variable.
        /// <example>
        /// For example:
        /// <code>
        /// var observer = new ReferencesObserver(myNode, myCountVariable);
        /// </code>
        /// where `myNode` is an instance of IUANode and `myCountVariable` is an instance of IUAVariable.
        /// </example>
        /// </summary>
        /// <param name="nodeToMonitor">The node to monitor for references.</param>
        /// <param name="countVariable">The variable that will be incremented each time a reference is made.</param>
        /// <returns>
        /// The initialized observer object.
        /// </returns>
        /// <remarks>
        /// This method sets up the observer's state by assigning it the given node and variable.
        /// </remarks>
        public ReferencesObserver(IUANode nodeToMonitor, IUAVariable countVariable)
        {
            this.nodeToMonitor = nodeToMonitor;
            this.countVariable = countVariable;
        }

        /// <summary>
        /// Initializes the 'countVariable' with the number of child nodes in 'nodeToMonitor'.
        /// <example>
        /// For example:
        /// <code>
        /// Initialize(nodeToMonitor);
        /// </code>
        /// The 'countVariable' will be set to the number of children in 'nodeToMonitor'.
        /// </example>
        /// </summary>
        /// <param name="nodeToMonitor">The node whose child count needs to be initialized.</param>
        public void Initialize()
        {
            countVariable.Value = nodeToMonitor.Children.Count;
        }

        /// <summary>
        /// The method increments a count variable when a reference node is added to the system.
        /// It checks if the reference type ID allows for adding references before incrementing the counter.
        /// </summary>
        /// <param name="sourceNode">The source node initiating the addition.</param>
        /// <param name="targetNode">The target node receiving the reference.</param>
        /// <param name="referenceTypeId">The type identifier of the reference being added.</param>
        /// <param name="senderId">The sender's unique identifier who initiated the event.</param>
        /// </param>
        /// <remarks>
        /// If the reference type is allowed, the method increments the 'countVariable' by one.
        /// This could be used to track or monitor the occurrences of certain types of references.
        /// </remarks>
        public void OnReferenceAdded(IUANode sourceNode, IUANode targetNode, NodeId referenceTypeId, ulong senderId)
        {
            if (IsReferenceAllowed(referenceTypeId))
            {
                ++countVariable.Value;
            }
        }

        /// <summary>
        /// This method decrements the count variable when a reference removal event occurs.
        /// </summary>
        /// <param name="sourceNode">The source node involved in the reference removal.</param>
        /// <param name="targetNode">The target node associated with the removed reference.</param>
        /// <param name="referenceTypeId">The type ID of the referenced node.</param>
        /// <param name="senderId">The identifier of the sender of the event.</param>
        /// <remarks>
        /// The method checks if a reference is allowed based on the referenceTypeId and updates the countVariable accordingly.
        /// </remarks>
        public void OnReferenceRemoved(IUANode sourceNode, IUANode targetNode, NodeId referenceTypeId, ulong senderId)
        {
            if (IsReferenceAllowed(referenceTypeId) && countVariable.Value > 0)
            {
                --countVariable.Value;
            }
        }

        /// <summary>
        /// Determines if a reference type allows references.
        /// <example>
        /// For example:
        /// <code>
        /// bool allowed = IsReferenceAllowed(NodeId.UAManagedCore.OpcUa.ReferenceTypes.HasComponent);
        /// </code>
        /// results in <c>allowed</c>'s value being true or false based on whether the specified reference type allows references.
        /// </example>
        /// </summary>
        /// <param name="referenceTypeId">The reference type ID to check.</param>
        /// <returns>
        /// A boolean indicating whether the reference type allows references.
        /// </returns>
        public bool IsReferenceAllowed(NodeId referenceTypeId)
        {
            return referenceTypeId == UAManagedCore.OpcUa.ReferenceTypes.HasComponent ||
                   referenceTypeId == UAManagedCore.OpcUa.ReferenceTypes.HasOrderedComponent;
        }

        private IUANode nodeToMonitor;
        private IUAVariable countVariable;
    }

    private ReferencesObserver referencesObserver;
    private IEventRegistration referencesEventRegistration;
}