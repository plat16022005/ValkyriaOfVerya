using System;

/// <summary>
/// [Model] Định nghĩa một điều khoản / chính sách đồng bộ với Firestore GameConfig/Terms & GameConfig/Policy.
/// </summary>
[Serializable]
public class GameTermItem
{
    public string Id { get; set; }
    public string Title { get; set; }
    public string Content { get; set; }

    public GameTermItem() { }

    public GameTermItem(string id, string title, string content)
    {
        Id = id;
        Title = title;
        Content = content;
    }
}
