using UnityEngine;

namespace GardenWise
{
    // owner 3 - one square of soil: keeps its moisture, what was added to it and the plant growing on it
    public class SoilTile : MonoBehaviour
    {
        [SerializeField] private Plant plantPrefab;
        [SerializeField] private Transform plantPoint;
        [SerializeField] private float moisturePerLitre = 10f;

        [Header("Visuals (optional)")]
        [Tooltip("Shown while the player aims at this tile")]
        [SerializeField] private GameObject highlight;
        [Tooltip("Shown once mulch has been added")]
        [SerializeField] private GameObject mulchVisual;
        [Tooltip("Dark rich soil shown once compost has been added")]
        [SerializeField] private GameObject compostVisual;
        [Tooltip("White tunnel shown while the tile is covered by a frost fleece")]
        [SerializeField] private GameObject fleeceVisual;
        [Tooltip("Drip line shown once a drip kit has been installed")]
        [SerializeField] private GameObject dripVisual;

        public float Moisture { get; private set; } = 50f;
        public bool HasMulch { get; private set; }
        public bool HasCompost { get; private set; }
        public bool HasFleece { get; private set; }
        public bool HasDrip { get; private set; }
        public Plant CurrentPlant { get; private set; }

        public float MoisturePerLitre
        {
            get { return moisturePerLitre; }
        }

        private void Awake()
        {
            SetHighlighted(false);
            RefreshVisuals();
        }

        // returns the litres that were wasted (soil already full)
        public float AddWater(float litres)
        {
            float before = Moisture;
            Moisture = Mathf.Clamp(Moisture + litres * moisturePerLitre, 0f, 100f);
            float usefulLitres = (Moisture - before) / moisturePerLitre;
            return litres - usefulLitres;
        }

        // used by the weather system at night (negative = drying)
        public void ChangeMoisture(float amount)
        {
            Moisture = Mathf.Clamp(Moisture + amount, 0f, 100f);
        }

        public void AddMulch()
        {
            HasMulch = true;
            RefreshVisuals();
        }

        // compost feeds the soil until the next harvest: the plant grows faster and gets back one health point
        public void AddCompost()
        {
            HasCompost = true;
            if (CurrentPlant != null) CurrentPlant.Heal(1);
            RefreshVisuals();
        }

        public void SetFleece(bool covered)
        {
            HasFleece = covered;
            RefreshVisuals();
        }

        public void InstallDrip()
        {
            HasDrip = true;
            RefreshVisuals();
        }

        public bool PlantCrop(CropData crop)
        {
            if (CurrentPlant != null || plantPrefab == null || crop == null) return false;

            Transform point = plantPoint != null ? plantPoint : transform;
            CurrentPlant = Instantiate(plantPrefab, point.position, Quaternion.identity, point);
            CurrentPlant.Setup(crop);
            GameEvents.RaisePlantPlanted(CurrentPlant);
            return true;
        }

        // after a harvest the soil is tired: the compost is used up
        public void ClearPlant()
        {
            if (CurrentPlant != null) Destroy(CurrentPlant.gameObject);
            CurrentPlant = null;
            HasCompost = false;
            RefreshVisuals();
        }

        // a new level starts on fresh soil: no plant, nothing added, default moisture
        public void ResetTile(float startMoisture)
        {
            ClearPlant();
            Moisture = Mathf.Clamp(startMoisture, 0f, 100f);
            HasMulch = false;
            HasCompost = false;
            HasFleece = false;
            HasDrip = false;
            RefreshVisuals();
            SetHighlighted(false);
        }

        // called by the Interactor when the player aims at this tile (or stops aiming at it)
        public void SetHighlighted(bool highlighted)
        {
            if (highlight != null) highlight.SetActive(highlighted);
        }

        private void RefreshVisuals()
        {
            if (mulchVisual != null) mulchVisual.SetActive(HasMulch);
            if (compostVisual != null) compostVisual.SetActive(HasCompost);
            if (fleeceVisual != null) fleeceVisual.SetActive(HasFleece);
            if (dripVisual != null) dripVisual.SetActive(HasDrip);
        }
    }
}
