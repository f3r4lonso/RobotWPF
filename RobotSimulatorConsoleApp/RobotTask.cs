using System;

namespace RobotSimulatorConsoleApp;

// Simple data object that describes one robot action.
public class RobotTask
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string Name { get; set; } = string.Empty;
    public string Type { get; set; } = string.Empty;
    public int ExecutionTimeMs { get; set; }
}
