#region Using directives
using System;
using UAManagedCore;
using OpcUa = UAManagedCore.OpcUa;
using FTOptix.NetLogic;
using FTOptix.OPCUAServer;
using FTOptix.UI;
using FTOptix.Alarm;
using FTOptix.HMIProject;
using FTOptix.NativeUI;
using FTOptix.CoreBase;
using System.Collections.Generic;
#endregion

public class NonExclusiveLevelAlarmWithEmailNotificationLogic : BaseNetLogic, IUAEventObserver
{
    public override void Start()
    {
        alarmObject = (AlarmController)Owner;
        previousActiveState = GetInitialActiveState();
        eventRegistration = alarmObject.RegisterUAEventObserver(this, OpcUa.ObjectTypes.AlarmConditionType);

        ReadAlarmProperties();
    }

    /// <summary>
    /// Reads alarm properties for an email notification logic.
    /// If no email user node is found, returns without further action.
    /// Otherwise, retrieves the email variable from the user node and sets it.
    /// Logs errors if the email variable cannot be found or is empty.
    /// </summary>
    /// <remarks>
    /// Invokes the `GetAlarmProperty` method to retrieve the email user node.
    /// Checks if the retrieved node exists.
    /// Retrieves the email variable using `GetVariable`.
    /// Validates that the email variable has a non-empty value.
    /// Logs error messages if conditions are not met.
    /// </remarks>
    private void ReadAlarmProperties()
    {
        emailUserNode = GetAlarmProperty("EmailUser");
        if (emailUserNode == null)
            return;

        var emailVariable = emailUserNode.GetVariable("Email");
        if (emailVariable == null)
        {
            Log.Error("NonExclusiveLevelAlarmWithEmailNotificationLogic", $"Could not find Email variable of {emailUserNode.BrowseName} user");
            return;
        }

        email = emailVariable.Value;
        if (string.IsNullOrEmpty(email))
        {
            Log.Error("NonExclusiveLevelAlarmWithEmailNotificationLogic", $"Email variable property missing in user {Log.Node(emailUserNode)} set in {Log.Node(alarmObject)}");
            return;
        }
    }

    public override void Stop()
    {
        eventRegistration?.Dispose();
    }

    /// <summary>
    /// This method processes an event by reading alarm properties and sending an email notification based on active state changes.
    /// <example>
    /// For example:
    /// <code>
    /// OnEvent(myNotifier, myEventType, new List<object>(), senderId);
    /// </code>
    /// will trigger the method with the specified parameters.
    /// </example>
    /// </summary>
    /// <param name="eventNotifier">The object that notifies about events.</param>
    /// <param name="eventType">The type of the event.</param>
    /// <param name="args">Additional arguments for the event.</param>
    /// <param name="senderId">The identifier of the sender.</param>
    public void OnEvent(IUAObject eventNotifier, IUAObjectType eventType, IReadOnlyList<object> args, ulong senderId)
    {
        var eventArguments = eventType.EventArguments;
        var currentActiveState = (bool)eventArguments.GetFieldValue(args, "ActiveState/Id");
        var alarmNode = InformationModel.Get<AlarmController>(eventNotifier.NodeId);

        if (!IsAlarmTransitioningFromInactiveState(currentActiveState))
            return;

        ReadAlarmProperties();
        var alarmMessage = ConstructAlarmEmailBody(eventArguments, args, alarmNode);
        SendAlarmEmail(alarmNode.BrowseName, alarmMessage);
    }

    /// <summary>
    /// This method checks the initial active state of alarms from the Retained Alarms node.
    /// <example>
    /// For example:
    /// <code>
    /// bool isActive = GetInitialActiveState();
    /// </code>
    /// results in <c>isActive</c> indicating whether the alarms are initially active or not.
    /// </example>
    /// </summary>
    /// <returns>
    /// A boolean value representing the initial active state of the alarms.
    /// </returns>
    private bool GetInitialActiveState()
    {
        var retainedAlarmsNode = InformationModel.Get(FTOptix.Alarm.Objects.RetainedAlarms);

        var retainedAlarm = retainedAlarmsNode.Find(alarmObject.BrowseName);
        if (retainedAlarm == null)
            return false;

        return retainedAlarm.GetVariable("ActiveState/Id").Value;
    }

    /// <summary>
    /// This method checks if an alarm transitioned from inactive state to active state.
    /// If it did, it updates the previousActiveState variable and returns true.
    /// Otherwise, it simply sets the previousActiveState to the currentActiveState and returns false.
    /// </summary>
    /// <param name="currentActiveState">The current state of the alarm.</param>
    /// <returns>
    /// A boolean indicating whether the transition occurred or not.
    /// </returns>
    /// <remarks>
    /// The method uses the previousActiveState variable to track the last known state before this call.
    /// It returns true if there was a transition from inactive to active, otherwise false.
    /// </remarks>
    private bool IsAlarmTransitioningFromInactiveState(bool currentActiveState)
    {
        if (!previousActiveState && currentActiveState)
        {
            previousActiveState = currentActiveState;
            return true;
        }

        previousActiveState = currentActiveState;
        return false;
    }

    /// <summary>
    /// This method constructs an email body for an alarm based on provided arguments and controller information.
    /// </summary>
    /// <param name="eventArguments">Object containing event-specific data.</param>
    /// <param name="args">List of objects representing event parameters.</param>
    /// <param name="alarmController">Instance of AlarmController with relevant browse name and message.</param>
    /// <returns>A string containing formatted details about the alarm.</returns>
    private string ConstructAlarmEmailBody(IEventArguments eventArguments, IReadOnlyList<object> args, AlarmController alarmController)
    {
        var alarmTimestamp = ((DateTime)eventArguments.GetFieldValue(args, "Time")).ToString("O");
        var alarmAckedState = eventArguments.GetFieldValue(args, "AckedState/Id").ToString();
        var alarmConfirmedState = eventArguments.GetFieldValue(args, "ConfirmedState/Id").ToString();

        var alarmMessage = $"Alarm name: {alarmController.BrowseName}\n" +
            $"Message: {alarmController.Message}\n" +
            $"Timestamp: {alarmTimestamp}\n" +
            $"Acked: {alarmAckedState}\n" +
            $"Confirmed: {alarmConfirmedState}";

        return alarmMessage;
    }

    /// <summary>
    /// Sends an email notification for a non-exclusive level alarm.
    /// <example>
    /// For example:
    /// <code>
    /// SendAlarmEmail("alarmBrowseName", "alarmMessage");
    /// </code>
    /// will trigger sending an email to <c>"email"</c>.
    /// </example>
    /// </summary>
    /// <param name="alarmBrowseName">The browse name of the alarm.</param>
    /// <param name="alarmMessage">The message associated with the alarm.</param>
    private void SendAlarmEmail(string alarmBrowseName, string alarmMessage)
    {
        var emailSender = GetAlarmProperty("EmailSender") as NetLogicObject;
        if (emailSender == null)
        {
            Log.Error("NonExclusiveLevelAlarmWithEmailNotificationLogic", "Could not send email: Invalid or missing EmailSender NetLogic");
            return;
        }

        Log.Info("NonExclusiveLevelAlarmWithEmailNotificationLogic", $"Sending email to {email}");
        var args = new string[] { email, alarmBrowseName, alarmMessage };
        emailSender.ExecuteMethod("SendEmail", args);
    }

    /// <summary>
    /// Retrieves an alarm property from the specified object and resolves it into a node.
    /// If the property cannot be found, an error message is logged and null is returned.
    /// If the resolved node is invalid or missing, another error message is logged and null is returned.
    /// Otherwise, the resolved node is returned as the result.
    /// </summary>
    /// <param name="propertyName">Name of the alarm property to retrieve.</param>
    /// <returns>The resolved alarm node, or null if an error occurs during retrieval or resolution.</returns>
    /// <remarks>
    /// For example:
    /// <code>
    /// IUANode alarmNode = NonExclusiveLevelAlarmWithEmailNotificationLogic.GetAlarmProperty("AlarmSeverity");
    /// </code>
    /// Results in <c>alarmNode</c> having a valid alarm severity node.
    /// </remarks>
    private IUANode GetAlarmProperty(string propertyName)
    {
        var property = alarmObject.GetVariable(propertyName);
        if (property == null)
        {
            Log.Error("NonExclusiveLevelAlarmWithEmailNotificationLogic", $"Alarm property {propertyName} could not be found");
            return null;
        }

        var propertyValue = (NodeId)property.Value;
        if (propertyValue == NodeId.Empty || propertyValue == null)
        {
            Log.Error("NonExclusiveLevelAlarmWithEmailNotificationLogic", $"Invalid or missing value for alarm property {propertyName}");
            return null;
        }

        var pointedNode = InformationModel.Get(propertyValue);
        if (pointedNode == null)
        {
            Log.Error("NonExclusiveLevelAlarmWithEmailNotificationLogic", $"Could not resolve alarm property {propertyName}");
            return null;
        }

        return pointedNode;
    }

    private string email;
    private bool previousActiveState;

    private IEventRegistration eventRegistration;
    private IUANode emailUserNode;
    private IUAObject alarmObject;
}
