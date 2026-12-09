namespace TaleGraph.Model.Entities
{
    public class Relationship
    {
        public int Id { get; set; }
        public int ProjectId { get; set; }
        public Project? Project { get; set; }

        public int FromCharacterId { get; set; }
        public Character? FromCharacter { get; set; }
        public int ToCharacterId { get; set; }
        public Character? ToCharacter { get; set; }

        public string? Kind { get; set; }
        public string? Description { get; set; }
    }
}
