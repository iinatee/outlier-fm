// Unity's two value types that PizzaLabels takes and gives, so that its placing is tested without the game.
namespace UnityEngine;

public struct Vector2
{
    public float x, y;
    public Vector2(float x, float y) { this.x = x; this.y = y; }
}

public struct Rect
{
    public float x, y, width, height;
    public Rect(float x, float y, float width, float height) { this.x = x; this.y = y; this.width = width; this.height = height; }
    public float xMax => x + width;
    public float yMax => y + height;
}
