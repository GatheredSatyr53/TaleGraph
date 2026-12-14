using System;
using System.Collections.Generic;

namespace TaleGraph.Model.Entities
{
    public class Project
    {
        public int Id { get; set; }
        public string Name { get; set; } = "";
        public byte[]? CoverImage { get; set; }
        public string Synopsis { get; set; } = "";
        public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
        public DateTime ModifiedUtc { get; set; } = DateTime.UtcNow;

        public List<Character> Characters { get; set; } = new();
        public List<Location> Locations { get; set; } = new();
        public List<Scene> Scenes { get; set; } = new();
        public List<Note> Notes { get; set; } = new();
        public List<Relationship> Relationships { get; set; } = new();
    }
}
