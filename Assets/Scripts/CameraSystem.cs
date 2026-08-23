using Unity.Cinemachine;
using UnityEngine;

// Orbit kamera oko ploce s glatkim dampingom.
// - Rotacija: drzi DESNI klik misa i povuci (prirodno), ili WASD (fallback).
// - Zoom: scroll.
// Sve se glatko priblizava ciljnim vrijednostima (feel!), umjesto da snapa.
public class CameraSystem : MonoBehaviour
{
    public CinemachineCamera cam;
    public Transform pivot;

    [Header("Rotacija / zoom")]
    public float keyRotateSpeed = 120f;   // WASD stupnjeva/s
    public float dragRotateSpeed = 6f;    // osjetljivost misa
    public float zoomSpeed = 8f;
    public float minZoom = 3f;
    public float maxZoom = 25f;
    public float minPitch = 15f;          // koliko dolje
    public float maxPitch = 80f;          // koliko gore

    [Header("Osjecaj")]
    public float smoothing = 10f;                 // veci = brze prati (manje "tromo")
    [Range(0.2f, 1f)] public float startCloser = 0.6f; // pocetni zoom (1 = kao u sceni)

    // U sceni je FollowOffset (0,0,-20), dakle y=0 -> kamera bi startala vodoravno i
    // ploca bi se vidjela iz ravnine (niz crnih valjaka) dok se rucno ne nagne.
    // Zato na startu odmah namjestim nagib i udaljenost da se cijela ploca vidi odozgo.
    [Header("Pocetni pogled")]
    public float pocetniPitch = 58f;
    public float pocetnaUdaljenost = 26f;

    CinemachineFollow follow;

    // ciljne vrijednosti (input mijenja ove), a stvarne ih glatko sustizu
    float targetYaw, targetPitch, targetDistance;
    float yaw, pitch, distance;

    void Start()
    {
        follow = cam.GetComponent<CinemachineFollow>();

        Vector3 offset = follow.FollowOffset;
        distance = offset.magnitude;
        yaw = Mathf.Atan2(offset.x, offset.z) * Mathf.Rad2Deg;
        pitch = Mathf.Asin(Mathf.Clamp(offset.y / Mathf.Max(distance, 0.0001f), -1f, 1f)) * Mathf.Rad2Deg;

        // pocni malo blize (kamera je bila preudaljena)
        distance = Mathf.Clamp(distance * startCloser, minZoom, maxZoom);

        // nagib i udaljenost namjesti tako da se odmah vidi cijela ploca odozgo,
        // umjesto da igrac mora rucno drzati W na pocetku
        pitch = Mathf.Clamp(pocetniPitch, minPitch, maxPitch);
        distance = Mathf.Clamp(pocetnaUdaljenost, minZoom, maxZoom);

        targetYaw = yaw;
        targetPitch = pitch;
        targetDistance = distance;
    }

    void Update()
    {
        // --- ROTACIJA: drag desnim klikom ---
        if (Input.GetMouseButton(1))
        {
            targetYaw   += Input.GetAxisRaw("Mouse X") * dragRotateSpeed;
            targetPitch -= Input.GetAxisRaw("Mouse Y") * dragRotateSpeed;
        }

        // --- ROTACIJA: WASD (fallback) ---
        if (Input.GetKey(KeyCode.A)) targetYaw   -= keyRotateSpeed * Time.deltaTime;
        if (Input.GetKey(KeyCode.D)) targetYaw   += keyRotateSpeed * Time.deltaTime;
        if (Input.GetKey(KeyCode.W)) targetPitch += keyRotateSpeed * Time.deltaTime;
        if (Input.GetKey(KeyCode.S)) targetPitch -= keyRotateSpeed * Time.deltaTime;

        targetPitch = Mathf.Clamp(targetPitch, minPitch, maxPitch);

        // --- ZOOM ---
        float scroll = Input.GetAxis("Mouse ScrollWheel");
        targetDistance = Mathf.Clamp(targetDistance - scroll * zoomSpeed, minZoom, maxZoom);

        // --- SMOOTHING (frame-rate neovisno) ---
        float t = 1f - Mathf.Exp(-smoothing * Time.deltaTime);
        yaw = Mathf.LerpAngle(yaw, targetYaw, t);
        pitch = Mathf.Lerp(pitch, targetPitch, t);
        distance = Mathf.Lerp(distance, targetDistance, t);

        // --- SPHERICAL -> offset ---
        float yawRad = yaw * Mathf.Deg2Rad;
        float pitchRad = pitch * Mathf.Deg2Rad;

        Vector3 offset = new Vector3(
            Mathf.Cos(pitchRad) * Mathf.Sin(yawRad),
            Mathf.Sin(pitchRad),
            Mathf.Cos(pitchRad) * Mathf.Cos(yawRad)
        ) * distance;

        follow.FollowOffset = offset;
    }
}
