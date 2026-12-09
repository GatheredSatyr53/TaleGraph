using System;

namespace TaleGraph.Model.Entities
{
    public class Note
    {
        public int Id { get; set; }
        public int ProjectId { get; set; }
        public Project? Project { get; set; }

        public string Title { get; set; } = "";
        public string? Body { get; set; }
        public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
    }
}
