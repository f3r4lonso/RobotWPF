using System;

namespace RobotSimulatorConsoleApp;

    public class RobotTask
    {
        public string Id { get; set; } = Guid.NewGuid().ToString();
        public string Name { get; set; } = string.Empty;
        public string Type { get; set; } = string.Empty;
        public int ExecutionTimeMs { get; set; }

        public RobotTask CloneWithNewId()
        {
            return new RobotTask
            {
                Id = Guid.NewGuid().ToString(),
                Name = this.Name,
                Type = this.Type,
                ExecutionTimeMs = this.ExecutionTimeMs
            };
        }
    }
