using UnityEngine;

public class PlayerInputManager : MonoBehaviour
{
    public Vector2 MovementInput { get; private set; }
    public bool JumpInputDown { get; private set; }
    public bool JumpInputUp { get; private set; }
    public bool JumpInputHeld { get; private set; }
    public bool CrouchInput { get; private set; }
    public bool GravityPowerInputDown { get; private set; }
    public bool InteractInputDown { get; private set; }

    void Update()
    {
        // Interactuar (monolito, etc.): tecla F
        InteractInputDown = Input.GetKeyDown(KeyCode.F);

        // Poder de gravedad invertida: tecla E o clic derecho
        GravityPowerInputDown = Input.GetKeyDown(KeyCode.E) || Input.GetMouseButtonDown(1);

        MovementInput = new Vector2(Input.GetAxis("Horizontal"), Input.GetAxis("Vertical"));
        JumpInputDown = Input.GetButtonDown("Jump");
        JumpInputUp = Input.GetButtonUp("Jump");
        JumpInputHeld = Input.GetButton("Jump");
        
        // Asumimos que Agacharse es con Control, C o algún botón del mando
        CrouchInput = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.C) || Input.GetButton("Fire3"); 
    }
}
