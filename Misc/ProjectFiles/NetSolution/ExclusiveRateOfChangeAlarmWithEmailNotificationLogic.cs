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

public class ExclusiveRateOfChangeAlarmWithEmailNotificationLogic : BaseNetLogic, IUAEventObserver
{
    public override void Start()
    {
        alarmObject = (AlarmController)Owner;
        previousActiveState = GetInitialActiveState();
        eventRegistration = alarmObject.RegisterUAEventObserver(this, OpcUa.ObjectTypes.AlarmConditionType);

        ReadAlarmProperties();
    }

    /// <summary>
    /// Reads alarm properties related to email notifications.
    /// If an email user node is found with an Email variable, it retrieves the email address.
    /// If no email variable is found or the email address is empty, logs an error message.
    /// </summary>
    /// <remarks>
    /// Assumes that 'GetAlarmProperty' is a function used to retrieve alarm-related properties from nodes.
    /// The method ensures proper handling of null references and edge cases where the Email variable might be absent or invalid.
    /// </remarks>
    private void ReadAlarmProperties()
    {
        emailUserNode = GetAlarmProperty("EmailUser");
        if (emailUserNode == null)
            return;

        var emailVariable = emailUserNode.GetVariable("Email");
        if (emailVariable == null)
        {
            Log.Error("ExclusiveRateOfChangeAlarmWithEmailNotificationLogic", $"Could not find Email variable of {emailUserNode.BrowseName} user");
            return;
        }

        email = emailVariable.Value;
        if (string.IsNullOrEmpty(email))
        {
            Log.Error("ExclusiveRateOfChangeAlarmWithEmailNotificationLogic", $"Email variable property missing in user {Log.Node(emailUserNode)} set in {Log.Node(alarmObject)}");
            return;
        }
    }

    public override void Stop()
    {
        eventRegistration?.Dispose();
    }

    /// <summary>
    /// Handles an event by reading alarm properties, constructing an email message, and sending it.
    /// </summary>
    /// <param name="eventNotifier">The object that notifies about the event.</param>
    /// <param name="eventType">The type of the event.</param>
    /// <param name="args">The arguments associated with the event.</param>
    /// <param name="senderId">The ID of the sender.</param>
    /// <remarks>
    /// Reads alarm properties, constructs an email body based on provided arguments and alarm node information,
    /// and sends the email.
    /// </remarks>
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
    /// This method checks the initial active state of alarms by retrieving information about retained alarms from the model.
    /// If no retained alarm with an active state exists, it returns false; otherwise, it retrieves and returns the value of the 'ActiveState/Id' variable.
    /// </summary>
    /// <returns>
    /// A boolean indicating whether there is an active state for any retained alarm or not.
    /// </returns>
    /// <remarks>
    /// Retrieves data from the FTOptix.Alarm.Objects.RetainedAlarms node and checks if there's an active state using the 'ActiveState/Id' variable.
    /// Returns true if an active state is found, false otherwise.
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
    /// This method checks if an alarm has transitioned from an inactive state to an active one.
    /// If it has, it updates the previous active state and returns true.
    /// Otherwise, it updates the previous active state and returns false.
    /// </summary>
    /// <param name="currentActiveState">The current state of the alarm.</param>
    /// <returns>
    /// A boolean indicating whether the transition occurred or not.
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
    /// Constructs an email body for an alarm message based on provided arguments and controller details.
    /// <example>
    /// For example:
    /// <code>
    /// string body = ConstructAlarmEmailBody(new EventArguments(), new List<object>(), new AlarmController());
    /// </code>
    /// results in <c>body</c> containing formatted information about the alarm.
    /// </example>
    /// </summary>
    /// <param name="eventArguments">Event arguments containing relevant data.</param>
    /// <param name="args">List of objects representing additional arguments.</param>
    /// <param name="alarmcontroller">Alarm controller object with browse name and message properties.</param>
    /// <returns>A string representing the constructed alarm email body.</returns>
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
    /// This method sends an email notification for an exclusive rate of change alarm.
    /// If the EmailSender property is invalid or missing, it logs an error and exits without sending the email.
    /// Otherwise, it logs the email address before executing the 'SendEmail' method with the provided arguments.
    /// </summary>
    /// <param name="alarmBrowseName">The browse name associated with the alarm.</param>
    /// <param name="alarmMessage">The message describing the alarm.</param>
    private void SendAlarmEmail(string alarmBrowseName, string alarmMessage)
    {
        var emailSender = GetAlarmProperty("EmailSender") as NetLogicObject;
        if (emailSender == null)
        {
            Log.Error("ExclusiveRateOfChangeAlarmWithEmailNotificationLogic", "Could not send email: Invalid or missing EmailSender NetLogic");
            return;
        }

        Log.Info("ExclusiveRateOfChangeAlarmWithEmailNotificationLogic", $"Sending email to {email}");
        var args = new string[] { email, alarmBrowseName, alarmMessage };
        emailSender.ExecuteMethod("SendEmail", args);
    }

    /// <summary>
    /// This method retrieves an alarm property from the specified object.
    /// If the property cannot be found, it logs an error and returns null.
    /// If the retrieved property value is invalid or null, it also logs an error and returns null.
    /// Otherwise, it resolves the node referenced by the property value and returns the resolved node.
    /// </summary>
    /// <param name="propertyName">The name of the alarm property to retrieve.</param>
    /// <returns>The resolved node if the property exists and has a valid value; otherwise, null.</returns>
    private IUANode GetAlarmProperty(string propertyName)
    {
        var property = alarmObject.GetVariable(propertyName);
        if (property == null)
        {
            Log.Error("ExclusiveRateOfChangeAlarmWithEmailNotificationLogic", $"Alarm property {propertyName} could not be found");
            return null;
        }

        var propertyValue = (NodeId)property.Value;
        if (propertyValue == NodeId.Empty || propertyValue == null)
        {
            Log.Error("ExclusiveRateOfChangeAlarmWithEmailNotificationLogic", $"Invalid or missing value for alarm property {propertyName}");
            return null;
        }

        var pointedNode = InformationModel.Get(propertyValue);
        if (pointedNode == null)
        {
            Log.Error("ExclusiveRateOfChangeAlarmWithEmailNotificationLogic", $"Could not resolve alarm property {propertyName}");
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
