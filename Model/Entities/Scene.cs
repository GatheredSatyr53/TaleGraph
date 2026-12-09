namespace TaleGraph.Model.Entities
{
    public enum SceneStatus
    {
        Idea = 0,
        Draft = 1,
        Done = 2,
    }

    public class Scene
    {
        public int Id { get; set; }
        public int ProjectId { get; set; }
        public Project? Project { get; set; }

        public int? ParentId { get; set; }
        public Scene? Parent { get; set; }

        public int Order { get; set; }
        public string Title { get; set; } = "";
        public SceneStatus Status { get; set; } = SceneStatus.Idea;
        public string? Synopsis { get; set; }
        public string? Content { get; set; }
        public int? LocationId { get; set; }
        public Location? Location { get; set; }
    }
}
