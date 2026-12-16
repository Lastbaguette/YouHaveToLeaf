using System.Collections.Generic;
using TMPro;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.UI;
public class AlmanachManager : MonoBehaviour
{
    [SerializeField] private List<AlmanachPage> pages;
    [SerializeField] private TMP_Text titre;
    [SerializeField] private TMP_Text description;
    [SerializeField] private TMP_Text tip;
    [SerializeField] private Image image;
    [SerializeField] private Button boutonGauche;
    [SerializeField] private Button boutonDroit;

    private int pageActuelle;

    private void Start()
    {
        AfficherPage();
    }

    private void AfficherPage()
    {
        if (pages.Count == 0)
        {
            Debug.LogWarning("Aucune page dans l'almanach.", this);
            return;
        }

        AlmanachPage page = pages[pageActuelle];
        if (page == null)
        {
            Debug.LogWarning("La page de l'almanach n'est pas renseignée.", this);
            return;
        }
        boutonGauche.interactable = pages.Count > 0 && pageActuelle > 0;
        boutonDroit.interactable = pages.Count > 0 && pageActuelle < pages.Count - 1;
        titre.text = page.titre;
        tip.text = page.tip;
        description.text = page.description;
        image.sprite = page.image;
    }

    public void PageSuivante()
    {
        if (pageActuelle < pages.Count - 1)
        {
            pageActuelle++;
            AfficherPage();
        }
    }

    public void PagePrecedente()
    {
        if (pageActuelle > 0)
        {
            pageActuelle--;
            AfficherPage();
        }
    }
}