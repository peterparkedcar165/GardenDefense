// one thing that is shown on a body or several (BodyLights): an attack's light, a hit's sparks, a heal
public abstract class BodyShow
{
    // seconds: of game time since the last frame. false once there is nothing more to come: it is taken out then
    public abstract bool Step(float seconds);
    // asks its spots for everything it shows this frame
    public abstract void Draw();
    // it is over: lets go of its spots
    public abstract void End();
}
