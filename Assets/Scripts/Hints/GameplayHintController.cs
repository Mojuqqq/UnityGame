using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;


public class GameplayHintController :
    MonoBehaviour
{
    [Header("Gameplay")]

    [SerializeField]
    private GridManager gridManager;


    [Header("Buttons")]

    [SerializeField]
    private Button revealPieceButton;

    [SerializeField]
    private Button revealEmptyCellsButton;


[Header("Counters")]

[SerializeField]
private TMP_Text revealPieceCountText;

[SerializeField]
private TMP_Text emptyCellsCountText;


    [Header("Piece Hint")]

    [SerializeField]
    [Range(0.05f, 1f)]
    private float pieceHintAlpha =
        0.45f;


    [Header("Empty Cells Hint")]

    [SerializeField]
    [Min(1)]
    private int emptyCellsPerUse =
        3;


    private LevelData currentLevel;

    private bool HintsUnlocked => currentLevel != null &&
        TutorialFeatureUnlocks.CanUseHints(currentLevel.LevelNumber);

    private void OnEnable()
    {
        TutorialProgress.Changed += OnTutorialProgressChanged;
        if (currentLevel != null)
            RefreshUI();
    }

    private void OnDisable()
    {
        TutorialProgress.Changed -= OnTutorialProgressChanged;
    }

    private void OnTutorialProgressChanged()
    {
        if (currentLevel != null)
            RefreshUI();
    }


    private readonly HashSet<int>
        revealedPieceIndices =
            new HashSet<int>();


    private readonly HashSet<Vector2Int>
        revealedEmptyCells =
            new HashSet<Vector2Int>();


    private bool subscribedToGrid;


    // =====================================================
    // INITIALIZE
    // =====================================================

    public void Initialize(
        LevelData levelData
    )
    {
        currentLevel =
            levelData;


        revealedPieceIndices.Clear();

        revealedEmptyCells.Clear();


        ClearAllCellHintVisuals();

        SubscribeToGrid();

        RefreshUI();
    }


    // =====================================================
    // HINT 1
    // REVEAL RANDOM PIECE
    // =====================================================

    public void RevealRandomPiece()
    {
        if (!HintsUnlocked)
        {
            return;
        }


        List<int> candidates =
            GetPieceHintCandidates();


        if (candidates.Count == 0)
        {
            RefreshUI();

            return;
        }


        if (!PlayerSaveService.TryUseHint(
    HintType.RevealPiece
))
{
    RefreshUI();
    return;
}


        if (AudioManager.Instance != null)
{
    AudioManager.Instance.PlaySfx(
        GameSfx.Hint
    );
}


        int randomIndex =
            Random.Range(
                0,
                candidates.Count
            );


        int pieceIndex =
            candidates[randomIndex];


        revealedPieceIndices.Add(
            pieceIndex
        );


        RefreshRevealedPieceVisuals();

        RefreshUI();

    }


    private List<int> GetPieceHintCandidates()
    {
        List<int> result =
            new List<int>();


        if (
            currentLevel == null ||
            currentLevel.Solution == null
        )
        {
            return result;
        }


        foreach (
            LevelSolutionEntry entry
            in currentLevel.Solution
        )
        {
            if (entry == null)
            {
                continue;
            }


            int pieceIndex =
                entry.PieceIndex;


            // Уже раскрывали эту фигуру.
            if (
                revealedPieceIndices.Contains(
                    pieceIndex
                )
            )
            {
                continue;
            }


            Vector2Int[] cells =
                currentLevel.GetSolutionCells(
                    entry
                );


            // Если вся область уже занята,
            // подсказка ничего нового не даст.
            if (
                AreAllCellsOccupied(
                    cells
                )
            )
            {
                continue;
            }


            result.Add(
                pieceIndex
            );
        }


        return result;
    }


    private void RefreshRevealedPieceVisuals()
    {
        if (
            currentLevel == null ||
            gridManager == null
        )
        {
            return;
        }


        foreach (
            int pieceIndex
            in revealedPieceIndices
        )
        {
            LevelSolutionEntry entry =
                currentLevel
                    .GetSolutionEntryByPieceIndex(
                        pieceIndex
                    );


            if (entry == null)
            {
                continue;
            }


            Vector2Int[] cells =
                currentLevel.GetSolutionCells(
                    entry
                );


            bool filled =
                AreAllCellsOccupied(
                    cells
                );


            Color hintColor =
                currentLevel
                    .Pieces[pieceIndex]
                    .Color;


            hintColor.a =
                pieceHintAlpha;


            foreach (
                Vector2Int coordinate
                in cells
            )
            {
                GridCell cell =
                    gridManager.GetCell(
                        coordinate.x,
                        coordinate.y
                    );


                if (cell == null)
                {
                    continue;
                }


                if (filled)
                {
                    cell.HideSolutionHint();
                }
                else
                {
                    cell.ShowSolutionHint(
                        hintColor
                    );
                }
            }
        }
    }


    // =====================================================
    // HINT 2
    // REVEAL EMPTY CELLS
    // =====================================================

    public void RevealRandomEmptyCells()
    {
        if (!HintsUnlocked)
        {
            return;
        }


        List<Vector2Int> candidates =
            GetEmptyCellCandidates();


        if (candidates.Count == 0)
        {
            RefreshUI();

            return;
        }


        if (!PlayerSaveService.TryUseHint(
    HintType.RevealEmptyCells
))
{
    RefreshUI();
    return;
}


        if (AudioManager.Instance != null)
{
    AudioManager.Instance.PlaySfx(
        GameSfx.Hint
    );
}

        int revealCount =
            Mathf.Min(
                emptyCellsPerUse,
                candidates.Count
            );


        for (
            int i = 0;
            i < revealCount;
            i++
        )
        {
            int randomIndex =
                Random.Range(
                    0,
                    candidates.Count
                );


            Vector2Int coordinate =
                candidates[randomIndex];


            candidates.RemoveAt(
                randomIndex
            );


            revealedEmptyCells.Add(
                coordinate
            );


            GridCell cell =
                gridManager.GetCell(
                    coordinate.x,
                    coordinate.y
                );


            if (cell != null)
            {
                cell.ShowEmptyHint();
            }
        }


        RefreshUI();

    }


    private List<Vector2Int>
        GetEmptyCellCandidates()
    {
        List<Vector2Int> result =
            new List<Vector2Int>();


        if (
            currentLevel == null ||
            gridManager == null
        )
        {
            return result;
        }


        HashSet<Vector2Int>
            solutionOccupied =
                GetSolutionOccupiedCells();


        HashSet<Vector2Int>
            blocked =
                new HashSet<Vector2Int>();


        if (currentLevel.BlockedCells != null)
        {
            foreach (
                Vector2Int coordinate
                in currentLevel.BlockedCells
            )
            {
                blocked.Add(
                    coordinate
                );
            }
        }


        for (
            int y = 0;
            y < currentLevel.Rows;
            y++
        )
        {
            for (
                int x = 0;
                x < currentLevel.Columns;
                x++
            )
            {
                Vector2Int coordinate =
                    new Vector2Int(
                        x,
                        y
                    );


                // По правильному решению
                // здесь должна стоять фигура.
                if (
                    solutionOccupied.Contains(
                        coordinate
                    )
                )
                {
                    continue;
                }


                // Blocked cells игрок уже видит.
                if (
                    blocked.Contains(
                        coordinate
                    )
                )
                {
                    continue;
                }


                // Уже показывали эту клетку.
                if (
                    revealedEmptyCells.Contains(
                        coordinate
                    )
                )
                {
                    continue;
                }


                result.Add(
                    coordinate
                );
            }
        }


        return result;
    }


    private HashSet<Vector2Int>
        GetSolutionOccupiedCells()
    {
        HashSet<Vector2Int> result =
            new HashSet<Vector2Int>();


        if (
            currentLevel == null ||
            currentLevel.Solution == null
        )
        {
            return result;
        }


        foreach (
            LevelSolutionEntry entry
            in currentLevel.Solution
        )
        {
            if (entry == null)
            {
                continue;
            }


            Vector2Int[] cells =
                currentLevel.GetSolutionCells(
                    entry
                );


            foreach (
                Vector2Int coordinate
                in cells
            )
            {
                result.Add(
                    coordinate
                );
            }
        }


        return result;
    }


    // =====================================================
    // GRID CHANGE
    // =====================================================

    private void HandleGridChanged()
    {
        RefreshRevealedPieceVisuals();

        RefreshUI();
    }


    // =====================================================
    // HELPERS
    // =====================================================

    private bool AreAllCellsOccupied(
        IReadOnlyList<Vector2Int> cells
    )
    {
        if (
            cells == null ||
            cells.Count == 0
        )
        {
            return false;
        }


        foreach (
            Vector2Int coordinate
            in cells
        )
        {
            GridCell cell =
                gridManager.GetCell(
                    coordinate.x,
                    coordinate.y
                );


            if (
                cell == null ||
                !cell.IsOccupied()
            )
            {
                return false;
            }
        }


        return true;
    }


    // =====================================================
    // UI
    // =====================================================

    private void RefreshUI()
{
    int pieceHints =
        PlayerResources.GetHintCount(
            HintType.RevealPiece
        );


    int emptyHints =
        PlayerResources.GetHintCount(
            HintType.RevealEmptyCells
        );


    if (revealPieceCountText != null)
    {
        revealPieceCountText.text =
            pieceHints.ToString();
    }


    if (emptyCellsCountText != null)
    {
        emptyCellsCountText.text =
            emptyHints.ToString();
    }


    if (revealPieceButton != null)
    {
        revealPieceButton.interactable =
            HintsUnlocked && pieceHints > 0
            &&
            GetPieceHintCandidates()
                .Count > 0;
    }


    if (revealEmptyCellsButton != null)
    {
        revealEmptyCellsButton.interactable =
            HintsUnlocked && emptyHints > 0
            &&
            GetEmptyCellCandidates()
                .Count > 0;
    }
}

    // =====================================================
    // VISUAL RESET
    // =====================================================

    private void ClearAllCellHintVisuals()
    {
        if (gridManager == null)
        {
            return;
        }


        for (
            int y = 0;
            y < gridManager.Rows;
            y++
        )
        {
            for (
                int x = 0;
                x < gridManager.Columns;
                x++
            )
            {
                GridCell cell =
                    gridManager.GetCell(
                        x,
                        y
                    );


                if (cell != null)
                {
                    cell.ClearGameplayHints();
                }
            }
        }
    }


    // =====================================================
    // EVENTS
    // =====================================================

    private void SubscribeToGrid()
    {
        if (
            subscribedToGrid ||
            gridManager == null
        )
        {
            return;
        }


        gridManager.GridChanged +=
            HandleGridChanged;


        subscribedToGrid =
            true;
    }


    private void UnsubscribeFromGrid()
    {
        if (
            !subscribedToGrid ||
            gridManager == null
        )
        {
            return;
        }


        gridManager.GridChanged -=
            HandleGridChanged;


        subscribedToGrid =
            false;
    }


    private void OnDestroy()
    {
        UnsubscribeFromGrid();
    }
}