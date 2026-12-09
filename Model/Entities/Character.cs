namespace TaleGraph.Model.Entities
{
    public class Character
    {
        public int Id { get; set; }
        public int ProjectId { get; set; }
        public Project? Project { get; set; }

        public string Name { get; set; } = "";
        public string? Nickname { get; set; }
        public string? Role { get; set; }
        public string? Appearance { get; set; }
        public string? Personality { get; set; }
        public string? Background { get; set; }
        public string? Goals { get; set; }
        public string? Notes { get; set; }
    }
}
