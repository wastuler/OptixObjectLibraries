#region Using directives
using System;
using UAManagedCore;
using OpcUa = UAManagedCore.OpcUa;
using FTOptix.HMIProject;
using FTOptix.OPCUAServer;
using FTOptix.UI;
using FTOptix.NativeUI;
using FTOptix.CoreBase;
using FTOptix.NetLogic;
using FTOptix.Alarm;
using System.Collections.Generic;
#endregion

public class ExclusiveLevelAlarmWithEmailNotificationLogic : BaseNetLogic, IUAEventObserver
{
    public override void Start()
    {
        alarmObject = (AlarmController)Owner;
        previousActiveState = GetInitialActiveState();
        eventRegistration = alarmObject.RegisterUAEventObserver(this, OpcUa.ObjectTypes.AlarmConditionType);

        ReadAlarmProperties();
    }

    /// <summary>
    /// Reads alarm properties for an exclusive level with email notification logic.
    /// If no email user node is found or the email variable cannot be retrieved,
    /// this method logs an error and returns without setting the email property.
    /// </summary>
    /// <remarks>
    /// Assumes that 'alarmObject' is already initialized and represents the alarm object.
    /// The method retrieves the 'EmailUser' node from the alarm object and checks its existence.
    /// It then attempts to retrieve the 'Email' variable from the 'EmailUser' node.
    /// If either step fails, it logs an error message and does not proceed further.
    /// Finally, it sets the 'email' property based on the retrieved email value.
    /// </remarks>
    private void ReadAlarmProperties()
    {
        emailUserNode = GetAlarmProperty("EmailUser");
        if (emailUserNode == null)
            return;

        var emailVariable = emailUserNode.GetVariable("Email");
        if (emailVariable == null)
        {
            Log.Error("ExclusiveLevelAlarmWithEmailNotificationLogic", $"Could not find Email variable of {emailUserNode.BrowseName} user");
            return;
        }

        email = emailVariable.Value;
        if (string.IsNullOrEmpty(email))
        {
            Log.Error("ExclusiveLevelAlarmWithEmailNotificationLogic", $"Email variable property missing in user {Log.Node(emailUserNode)} set in {Log.Node(alarmObject)}");
            return;
        }
    }

    public override void Stop()
    {
        eventRegistration?.Dispose();
    }

    /// <summary>
    /// Handles an event by transitioning to active state, reading properties, constructing email body, and sending it.
    /// </summary>
    /// <param name="eventNotifier">The object notifying about the event.</param>
    /// <param name="eventType">Type of the event.</param>
    /// <param name="args">Event arguments containing necessary information.</param>
    /// <param name="senderId">Identifier of the sender.</param>
    /// </param>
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
    /// This method checks the initial active state from an alarm object.
    /// <example>
    /// For example:
    /// <code>
    /// bool isActive = GetInitialActiveState();
    /// </code>
    /// will determine whether the alarm is initially active or not.
    /// </example>
    /// </summary>
    /// <returns>
    /// A boolean value indicating whether the alarm is initially active.
    /// </returns>
    /// <remarks>
    /// The method retrieves information about retained alarms using the specified browse name,
    /// then searches for a specific alarm within that node. If found, it extracts the 'ActiveState/Id' variable's value.
    /// </remarks>
    private bool GetInitialActiveState()
    {
        var retainedAlarmsNode = InformationModel.Get(FTOptix.Alarm.Objects.RetainedAlarms);

        var retainedAlarm = retainedAlarmsNode.Find(alarmObject.BrowseName);
        if (retainedAlarm == null)
            return false;

        return retainedAlarm.GetVariable("ActiveState/Id").Value;
    }

    /// <summary>
    /// Determines whether the alarm is transitioning from an inactive state.
    /// If it's currently active but previously was inactive, sets the previous state and returns true.
    /// Otherwise, simply updates the previous state and returns false.
    /// </summary>
    /// <param name="currentActiveState">The current state of the alarm.</param>
    /// <returns>
    /// Returns true if the transition is occurring; otherwise, false.
    /// </returns>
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
    /// This method constructs an email body for an alarm based on provided arguments and controller details.
    /// <example>
    /// For example:
    /// <code>
    /// string emailBody = ConstructAlarmEmailBody(eventArguments, args, alarmcontroller);
    /// </code>
    /// results in <c>emailBody</c> containing the formatted alarm information.
    /// </example>
    /// </summary>
    /// <param name="eventArguments">Object containing event-specific data.</param>
    /// <param name="args">Array of objects representing argument values.</param>
    /// <param name="alarmController">Controller object providing alarm-related details.</param>
    /// <returns>A string containing the constructed alarm email body.</returns>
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
    /// Sends an email notification for an exclusive level alarm with message.
    /// If the 'EmailSender' property is invalid or missing, it logs an error.
    /// Otherwise, it sends the email using the specified email address, alarm browse name, and message.
    /// </summary>
    /// <param name="alarmBrowseName">The browse name associated with the alarm.</param>
    /// <param name="alarmMessage">The message to be included in the email.</param>
    /// <remarks>
    /// Logs an error if the 'EmailSender' property is null.
    /// Uses the provided email sender object to execute the 'SendEmail' method with the given arguments.
    /// </remarks>
    private void SendAlarmEmail(string alarmBrowseName, string alarmMessage)
    {
        var emailSender = GetAlarmProperty("EmailSender") as NetLogicObject;
        if (emailSender == null)
        {
            Log.Error("ExclusiveLevelAlarmWithEmailNotificationLogic", "Could not send email: Invalid or missing EmailSender NetLogic");
            return;
        }

        Log.Info("ExclusiveLevelAlarmWithEmailNotificationLogic", $"Sending email to {email}");
        var args = new string[] { email, alarmBrowseName, alarmMessage };
        emailSender.ExecuteMethod("SendEmail", args);
    }

    /// <summary>
    /// This method retrieves an alarm property from the alarm object and checks its validity.
    /// If the property cannot be found, an error is logged, and null is returned.
    /// If the value is invalid or missing, another error is logged, and null is returned.
    /// Otherwise, it resolves the node referenced by the property value and returns the resolved node.
    /// </summary>
    /// <param name="propertyName">The name of the alarm property to retrieve.</param>
    /// <returns>The resolved node if valid, otherwise null.</returns>
    private IUANode GetAlarmProperty(string propertyName)
    {
        var property = alarmObject.GetVariable(propertyName);
        if (property == null)
        {
            Log.Error("ExclusiveLevelAlarmWithEmailNotificationLogic", $"Alarm property {propertyName} could not be found");
            return null;
        }

        var propertyValue = (NodeId)property.Value;
        if (propertyValue == NodeId.Empty || propertyValue == null)
        {
            Log.Error("ExclusiveLevelAlarmWithEmailNotificationLogic", $"Invalid or missing value for alarm property {propertyName}");
            return null;
        }

        var pointedNode = InformationModel.Get(propertyValue);
        if (pointedNode == null)
        {
            Log.Error("ExclusiveLevelAlarmWithEmailNotificationLogic", $"Could not resolve alarm property {propertyName}");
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
