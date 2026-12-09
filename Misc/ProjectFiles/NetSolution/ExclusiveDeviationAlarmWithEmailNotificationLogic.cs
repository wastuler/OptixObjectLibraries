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

public class ExclusiveDeviationAlarmWithEmailNotificationLogic : BaseNetLogic, IUAEventObserver
{
    public override void Start()
    {
        alarmObject = (AlarmController)Owner;
        previousActiveState = GetInitialActiveState();
        eventRegistration = alarmObject.RegisterUAEventObserver(this, OpcUa.ObjectTypes.AlarmConditionType);

        ReadAlarmProperties();
    }

    /// <summary>
    /// Reads alarm properties for email notification logic.
    /// If no email user node is found, returns without further action.
    /// Attempts to retrieve an email variable from the specified user node.
    /// If the email variable is missing or empty, logs an error message and returns.
    /// </summary>
    /// <remarks>
    /// Assumes that the alarm object contains the necessary nodes for email configuration.
    /// Logs errors related to finding the email user node or its email variable.
    /// </remarks>
    private void ReadAlarmProperties()
    {
        emailUserNode = GetAlarmProperty("EmailUser");
        if (emailUserNode == null)
            return;

        var emailVariable = emailUserNode.GetVariable("Email");
        if (emailVariable == null)
        {
            Log.Error("ExclusiveDeviationAlarmWithEmailNotificationLogic", $"Could not find Email variable of {emailUserNode.BrowseName} user");
            return;
        }

        email = emailVariable.Value;
        if (string.IsNullOrEmpty(email))
        {
            Log.Error("ExclusiveDeviationAlarmWithEmailNotificationLogic", $"Email variable property missing in user {Log.Node(emailUserNode)} set in {Log.Node(alarmObject)}");
            return;
        }
    }

    public override void Stop()
    {
        eventRegistration?.Dispose();
    }

    /// <summary>
    /// This method handles an event by reading alarm properties, constructing an email body based on event arguments, and sending the email.
    /// </summary>
    /// <param name="eventNotifier">The object responsible for notifying about events.</param>
    /// <param name="eventType">The type of the event that occurred.</param>
    /// <param name="args">Additional data associated with the event.</param>
    /// <param name="senderId">Identifier of the sender of the event.</param>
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
    /// This method retrieves the initial active state from an alarm node.
    /// <example>
    /// For example:
    /// <code>
    /// bool isActive = GetInitialActiveState();
    /// </code>
    /// results in <c>isActive</c> indicating whether the alarm is initially active or not.
    /// </example>
    /// </summary>
    /// <returns>
    /// A boolean value representing the initial active state of the alarm.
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
    /// Determines whether the alarm transitioned from an inactive state to an active state.
    /// If it did, it updates the previousActiveState flag.
    /// Returns true if there was a transition, otherwise false.
    /// </summary>
    /// <param name="currentActiveState">The current active state of the alarm.</param>
    /// <returns>
    /// A boolean indicating whether the alarm transitioned from an inactive state to an active state or not.
    /// </returns>
    /// <remarks>
    /// The method checks if the previousActiveState is false and the currentActiveState is true.
    /// It then sets the previousActiveState to the current value and returns true if a transition occurred,
    /// otherwise it returns false.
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
    /// This method constructs an email body for an alarm based on provided arguments and alarm controller details.
    /// <example>
    /// For example:
    /// <code>
    /// string emailBody = ConstructAlarmEmailBody(new EventArguments(), new List<object>(), new AlarmController());
    /// </code>
    /// results in <c>emailBody</c> containing information about the alarm such as its name, message, timestamp, acknowledgment state, and confirmation state.
    /// </example>
    /// </summary>
    /// <param name="eventArguments">An instance of IEventArguments containing relevant data.</param>
    /// <param name="args">A list of objects representing field names within the event arguments.</param>
    /// <param name="alarmcontroller">An instance of AlarmController providing alarm-specific information.</param>
    /// <returns>A string containing formatted alarm details.</returns>
    /// <remarks>
    /// The constructed email body includes fields like alarm name, message, timestamp, acknowledgment state, and confirmation state.
    /// </remarks>
    private string ConstructAlarmEmailBody(IEventArguments eventArguments, IReadOnlyList<object> args, AlarmController alarmcontroller)
    {
        var alarmTimestamp = ((DateTime)eventArguments.GetFieldValue(args, "Time")).ToString("O");
        var alarmAckedState = eventArguments.GetFieldValue(args, "AckedState/Id").ToString();
        var alarmConfirmedState = eventArguments.GetFieldValue(args, "ConfirmedState/Id").ToString();

        var alarmMessage = $"Alarm name: {alarmcontroller.BrowseName}\n" +
            $"Message: {alarmcontroller.Message}\n" +
            $"Timestamp: {alarmTimestamp}\n" +
            $"Acked: {alarmAckedState}\n" +
            $"Confirmed: {alarmConfirmedState}";

        return alarmMessage;
    }

    /// <summary>
    /// Sends an email notification with an exclusive deviation alarm message.
    /// If the EmailSender property is invalid or missing, it logs an error.
    /// Otherwise, it sends the email using the provided email address, alarm browse name, and message.
    /// </summary>
    /// <param name="alarmBrowseName">The browse name of the alarm.</param>
    /// <param name="alarmMessage">The message of the alarm.</param>
    /// <remarks>
    /// The email sending process uses the ExecuteMethod method on the EmailSender object,
    /// passing the email address and alarm details as arguments.
    /// </remarks>
    /// 
    private void SendAlarmEmail(string alarmBrowseName, string alarmMessage)
    {
        var emailSender = GetAlarmProperty("EmailSender") as NetLogicObject;
        if (emailSender == null)
        {
            Log.Error("ExclusiveDeviationAlarmWithEmailNotificationLogic", "Could not send email: Invalid or missing EmailSender NetLogic");
            return;
        }

        Log.Info("ExclusiveDeviationAlarmWithEmailNotificationLogic", $"Sending email to {email}");
        var args = new string[] { email, alarmBrowseName, alarmMessage };
        emailSender.ExecuteMethod("SendEmail", args);
    }

    /// <summary>
    /// Retrieves an alarm property from the alarm object.
    /// If the property cannot be found, logs an error and returns null.
    /// If the value is null or empty, logs another error and returns null.
    /// If the node cannot be resolved, logs yet another error and returns null.
    /// Otherwise, returns the resolved node.
    /// </summary>
    /// <param name="propertyName">Name of the alarm property to retrieve.</param>
    /// <returns>The resolved node associated with the alarm property, or null if any errors occur.</returns>
    private IUANode GetAlarmProperty(string propertyName)
    {
        var property = alarmObject.GetVariable(propertyName);
        if (property == null)
        {
            Log.Error("ExclusiveDeviationAlarmWithEmailNotificationLogic", $"Alarm property {propertyName} could not be found");
            return null;
        }

        var propertyValue = (NodeId)property.Value;
        if (propertyValue == NodeId.Empty || propertyValue == null)
        {
            Log.Error("ExclusiveDeviationAlarmWithEmailNotificationLogic", $"Invalid or missing value for alarm property {propertyName}");
            return null;
        }

        var pointedNode = InformationModel.Get(propertyValue);
        if (pointedNode == null)
        {
            Log.Error("ExclusiveDeviationAlarmWithEmailNotificationLogic", $"Could not resolve alarm property {propertyName}");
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
