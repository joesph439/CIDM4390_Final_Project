namespace HeavyEquipmentMonitoring.Services;

public class InspectionChecklistService
{
    private static readonly string[] ChecklistItems =
    {
        // Question 1
        "Confirm the front and rear lights, backup alarms, and other visual and audible alarms are functioning properly.",

        // Question 2
        "Ensure the battery is connected and charged. Covers and guards in the engine compartment are installed and functioning properly.",

        // Question 3
        "Ensure fans and belts are free of fray, tears, or other damage.",

        // Question 4
        "Check for properly functioning brakes, looking for any noticeable damage on parts, air or fluid leaks.",

        // Question 5
        "Ensure all steps, handrails, and grab bars are secure and safe. Inspect all windows and mirrors looking for cracked or broken glass.",

        // Question 6
        "Confirm the seatbelt, safety harness, horn, and windshield wipers (if applicable) are all working properly.",

        // Question 7
        "Make sure all gauges and switches are working. Check the control panel for any warning lights, fault codes, or active alarms.",

        // Question 8
        "Confirm all tires or tracks are free of damage. Check for debris or air leaks on tires, or damage to track components such as rollers, wheels and sprockets.",

        // Question 9
        "Check fluid levels including fuel, engine oil, hydraulic oil, transmission fluid, engine coolant, and any other fluid compartments on the machine.",

        // Question 10
        "Check the machine for any damage to body, attachments, connections or other components that will prohibit normal operations."
    };
    private static readonly string[] ResponseOptions =
    {
        "Normal",
        "Monitor",
        "Attention",
        "N/A"
    };
    public IReadOnlyList<string> GetChecklistItems()
    {
        return Array.AsReadOnly(ChecklistItems);
    }
    public IReadOnlyList<string> GetResponseOptions()
    {
        return Array.AsReadOnly(ResponseOptions);
    }
    public bool IsValidResponse(string? response)
    {
        return response != null && ResponseOptions.Contains(response);
    }
    public bool RequiresNotes(string? response)
    {
        return response == "Monitor" || response == "Attention";
    }
    public bool RequiresSupervisorReview(string? response)
    {
        return response == "Attention";
    }
    public int GetChecklistCount()
    {
        return ChecklistItems.Length;
    }
}
