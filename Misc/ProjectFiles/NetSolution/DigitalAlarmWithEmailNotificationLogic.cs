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

public class DigitalAlarmWithEmailNotificationLogic : BaseNetLogic, IUAEventObserver
{
    public override void Start()
    {
        alarmObject = (AlarmController)Owner;
        previousActiveState = GetInitialActiveState();
        eventRegistration = alarmObject.RegisterUAEventObserver(this, OpcUa.ObjectTypes.AlarmConditionType);

        ReadAlarmProperties();
    }

    /// <summary>
    /// Reads alarm properties related to email notification logic.
    /// If an email variable cannot be found for the specified user node, logs an error message and returns without setting email.
    /// Validates that the email variable exists before attempting to retrieve its value.
    /// Sets the email variable with the retrieved value or logs an error if it's null or empty.
    /// </summary>
    /// <remarks>
    /// Logs errors if necessary when retrieving or processing email-related variables.
    /// </remarks>
    private void ReadAlarmProperties()
    {
        emailUserNode = GetAlarmProperty("EmailUser");
        if (emailUserNode == null)
            return;

        var emailVariable = emailUserNode.GetVariable("Email");
        if (emailVariable == null)
        {
            Log.Error("DigitalAlarmWithEmailNotificationLogic", $"Could not find Email variable of {emailUserNode.BrowseName} user");
            return;
        }

        email = emailVariable.Value;
        if (string.IsNullOrEmpty(email))
        {
            Log.Error("DigitalAlarmWithEmailNotificationLogic", $"Email variable property missing in user {Log.Node(emailUserNode)} set in {Log.Node(alarmObject)}");
            return;
        }
    }

    public override void Stop()
    {
        eventRegistration?.Dispose();
    }

    /// <summary>
    /// This method processes an event by reading alarm properties, constructing an email message based on the event arguments, and sending it to the specified recipient.
    /// </summary>
    /// <param name="eventNotifier">The notifier object for the event.</param>
    /// <param name="eventType">The type of the event.</param>
    /// <param name="args">A list containing event arguments.</param>
    /// <param name="senderId">The sender ID associated with the event.</param>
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
    /// This method retrieves the initial active state from the alarm information model.
    /// If no alarm with the specified browse name exists, it returns false.
    /// Otherwise, it returns the 'ActiveState/Id' variable's value.
    /// </summary>
    /// <returns>
    /// A boolean indicating whether an active state was found or not.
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
    /// This method checks whether the alarm state has transitioned from inactive to active.
    /// If it has, it sets the previous active state to the new one and returns true.
    /// Otherwise, it updates the previous active state to the current one and returns false.
    /// </summary>
    /// <param name="currentActiveState">The current active state of the alarm.</param>
    /// <returns>
    /// A boolean indicating whether the transition occurred (true) or not (false).
    /// </returns>
    /// <remarks>
    /// The method assumes that 'previousActiveState' exists before calling this method.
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
    /// This method constructs an email body for an alarm based on provided arguments and alarm controller information.
    /// <example>
    /// For example:
    /// <code>
    /// string body = ConstructAlarmEmailBody(eventArgs, args, alarmController);
    /// </code>
    /// results in <c>body</c>'s containing details about the alarm including its name, message, timestamp, acknowledgment status, and confirmation status.
    /// </example>
    /// </summary>
    /// <param name="eventArguments">Event arguments containing necessary data.</param>
    /// <param name="args">A list of objects representing field names and their corresponding values.</param>
    /// <param name="alarmcontroller">An instance of the alarm controller object.</param>
    /// <returns>
    /// A string containing the constructed email body with alarm details.
    /// </returns>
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
    /// This method sends an email notification for an alarm event.
    /// <example>
    /// For example:
    /// <code>
    /// SendAlarmEmail("EventA", "An issue has been detected.");
    /// </code>
    /// will trigger sending an email with the specified parameters.
    /// </example>
    /// </summary>
    /// <param name="alarmBrowseName">The browse name associated with the alarm.</param>
    /// <param name="alarmMessage">The message describing the alarm condition.</param>
    /// </returns>
    private void SendAlarmEmail(string alarmBrowseName, string alarmMessage)
    {
        var emailSender = GetAlarmProperty("EmailSender") as NetLogicObject;
        if (emailSender == null)
        {
            Log.Error("DigitalAlarmWithEmailNotificationLogic", "Could not send email: Invalid or missing EmailSender NetLogic");
            return;
        }

        Log.Info("DigitalAlarmWithEmailNotificationLogic", $"Sending email to {email}");
        var args = new string[] { email, alarmBrowseName, alarmMessage };
        emailSender.ExecuteMethod("SendEmail", args);
    }

    /// <summary>
    /// This method retrieves an Alarm Property from the given object.
    /// If the property cannot be found or has invalid/missing data, it logs an error and returns null.
    /// Otherwise, it converts the property's value into a node ID and returns the corresponding node.
    /// </summary>
    /// <param name="propertyName">The name of the alarm property to retrieve.</param>
    /// <returns>
    /// A node representing the retrieved alarm property, or null if any errors occur during retrieval.
    /// </returns>
    /// <remarks>
    /// Example usage:
    /// <code>
    /// IUANode alarmNode = GetAlarmProperty("TemperatureSensor");
    /// </code>
    /// Results in <c>alarmNode</c> being set to the appropriate node after resolving the alarm property.
    /// </remarks>
    private IUANode GetAlarmProperty(string propertyName)
    {
        var property = alarmObject.GetVariable(propertyName);
        if (property == null)
        {
            Log.Error("DigitalAlarmWithEmailNotificationLogic", $"Alarm property {propertyName} could not be found");
            return null;
        }

        var propertyValue = (NodeId)property.Value;
        if (propertyValue == NodeId.Empty || propertyValue == null)
        {
            Log.Error("DigitalAlarmWithEmailNotificationLogic", $"Invalid or missing value for alarm property {propertyName}");
            return null;
        }

        var pointedNode = InformationModel.Get(propertyValue);
        if (pointedNode == null)
        {
            Log.Error("DigitalAlarmWithEmailNotificationLogic", $"Could not resolve alarm property {propertyName}");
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
