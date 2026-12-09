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

public class NonExclusiveRateOfChangeAlarmWithEmailNotificationLogic : BaseNetLogic, IUAEventObserver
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
    /// If an email variable is not found for the specified user node, logs an error message and returns.
    /// Validates that the email address is not null or empty before proceeding with further operations.
    /// </summary>
    /// <remarks>
    /// The method reads the 'Email' property from the user node specified by the 'EmailUser' alarm property.
    /// It then checks whether the 'Email' variable exists within this user node.
    /// If the email variable cannot be located, it logs an error message indicating that the Email variable was not found.
    /// If the email variable is present but its value is null or empty, it logs another error message suggesting that the Email property might have been missed during configuration.
    /// After ensuring both conditions are met, the method retrieves the actual email address and stores it in the 'email' variable.
    /// </remarks>
    /// <param name="alarmObject">The object containing the alarm properties.</param>
    private void ReadAlarmProperties()
    {
        emailUserNode = GetAlarmProperty("EmailUser");
        if (emailUserNode == null)
            return;

        var emailVariable = emailUserNode.GetVariable("Email");
        if (emailVariable == null)
        {
            Log.Error("NonExclusiveRateOfChangeAlarmWithEmailNotificationLogic", $"Could not find Email variable of {emailUserNode.BrowseName} user");
            return;
        }

        email = emailVariable.Value;
        if (string.IsNullOrEmpty(email))
        {
            Log.Error("NonExclusiveRateOfChangeAlarmWithEmailNotificationLogic", $"Email variable property missing in user {Log.Node(emailUserNode)} set in {Log.Node(alarmObject)}");
            return;
        }
    }

    public override void Stop()
    {
        eventRegistration?.Dispose();
    }

    /// <summary>
    /// This method processes an event by checking if the object is transitioning from inactive state,
    /// reading alarm properties, constructing an email message, and sending it.
    /// </summary>
    /// <param name="eventNotifier">The notifier for the event.</param>
    /// <param name="eventType">The type of the event.</param>
    /// <param name="args">Additional arguments related to the event.</param>
    /// <param name="senderId">Identifier of the sender of the event.</param>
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
    /// Retrieves the initial active state from an alarm node.
    /// <example>
    /// For example:
    /// <code>
    /// bool isActive = GetInitialActiveState();
    /// </code>
    /// results in <c>isActive</c>'s value indicating whether the alarm is initially active or not.
    /// </example>
    /// </summary>
    /// <returns>
    /// A boolean value representing the initial active state of the alarm.
    /// </returns>
    /// <remarks>
    /// The method searches for a specific alarm object with a given browse name and retrieves its variable 'ActiveState/Id'.
    /// It then checks this variable's value to determine if the alarm is initially active.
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
    /// This method checks if an alarm transitioned from inactive state to active state.
    /// If it did, it updates the previous active state flag.
    /// Returns true if the transition occurred, otherwise false.
    /// </summary>
    /// <param name="currentActiveState">The current state of the alarm.</param>
    /// <returns>
    /// A boolean indicating whether the transition was made.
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
    /// This method constructs an email body for an alarm based on provided arguments and controller information.
    /// <example>
    /// For example:
    /// <code>
    /// string alarmEmailBody = ConstructAlarmEmailBody(eventArguments, args, alarmcontroller);
    /// </code>
    /// results in <c>alarmEmailBody</c> containing details about the alarm including its name, message, timestamp, acknowledgment state, and confirmation state.
    /// </example>
    /// </summary>
    /// <param name="eventArguments">An object containing event arguments.</param>
    /// <param name="args">A list of objects representing argument values.</param>
    /// <param name="alarmController">An instance of AlarmController with browse name and message properties.</param>
    /// <returns>
    /// A string containing details about the alarm.
    /// </returns>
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
    /// This method sends an email notification for a non-exclusive rate-of-change alarm.
    /// It retrieves the email sender from the configuration property and attempts to send the email using the provided browse name and message.
    /// If the email sender cannot be found, it logs an error and returns without sending the email.
    /// Otherwise, it logs the start of the email sending process and calls the email sender's 'SendEmail' method with the specified arguments.
    /// </summary>
    /// <param name="alarmBrowseName">The browse name associated with the alarm.</param>
    /// <param name="alarmMessage">The message content for the alarm.</param>
    private void SendAlarmEmail(string alarmBrowseName, string alarmMessage)
    {
        var emailSender = GetAlarmProperty("EmailSender") as NetLogicObject;
        if (emailSender == null)
        {
            Log.Error("NonExclusiveRateOfChangeAlarmWithEmailNotificationLogic", "Could not send email: Invalid or missing EmailSender NetLogic");
            return;
        }

        Log.Info("NonExclusiveRateOfChangeAlarmWithEmailNotificationLogic", $"Sending email to {email}");
        var args = new string[] { email, alarmBrowseName, alarmMessage };
        emailSender.ExecuteMethod("SendEmail", args);
    }

    /// <summary>
    /// This method retrieves an alarm property from the alarm object.
    /// If the property cannot be found, it logs an error and returns null.
    /// If the retrieved value is null or empty, another error is logged, and null is returned.
    /// Otherwise, it resolves the pointed node based on the given property value and returns the resolved node.
    /// </summary>
    /// <param name="propertyName">The name of the alarm property to retrieve.</param>
    /// <returns>The resolved node based on the provided property value, or null if any errors occur.</returns>
    private IUANode GetAlarmProperty(string propertyName)
    {
        var property = alarmObject.GetVariable(propertyName);
        if (property == null)
        {
            Log.Error("NonExclusiveRateOfChangeAlarmWithEmailNotificationLogic", $"Alarm property {propertyName} could not be found");
            return null;
        }

        var propertyValue = (NodeId)property.Value;
        if (propertyValue == NodeId.Empty || propertyValue == null)
        {
            Log.Error("NonExclusiveRateOfChangeAlarmWithEmailNotificationLogic", $"Invalid or missing value for alarm property {propertyName}");
            return null;
        }

        var pointedNode = InformationModel.Get(propertyValue);
        if (pointedNode == null)
        {
            Log.Error("NonExclusiveRateOfChangeAlarmWithEmailNotificationLogic", $"Could not resolve alarm property {propertyName}");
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
