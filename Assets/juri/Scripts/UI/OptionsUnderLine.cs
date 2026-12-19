using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Yarn.Unity;

[RequireComponent(typeof(LinePresenter))]
public class OptionsUnderLine : DialoguePresenterBase
{
    private LinePresenter linePresenter;
    private GameObject continueButton;
    private float fadeDownDuration;

    private void Awake()
    {
        linePresenter = GetComponent<LinePresenter>();
        fadeDownDuration = linePresenter.fadeDownDuration;
        continueButton = GetComponentInChildren<Button>(true).gameObject;

        DialogueRunner runner = GetComponentInParent<DialogueRunner>();
        List<DialoguePresenterBase> presenters = new List<DialoguePresenterBase>(runner.DialoguePresenters);
        presenters.Insert(0, this);
        runner.DialoguePresenters = presenters;
    }

    public override YarnTask OnDialogueStartedAsync()
    {
        linePresenter.lineText.text = "";
        linePresenter.characterNameText.text = "";
        return YarnTask.CompletedTask;
    }

    public override YarnTask OnDialogueCompleteAsync()
    {
        return YarnTask.CompletedTask;
    }

    public override YarnTask RunLineAsync(LocalizedLine line, LineCancellationToken token)
    {
        bool optionsAreNext = Array.IndexOf(line.Metadata, "lastline") >= 0;
        linePresenter.autoAdvance = optionsAreNext;
        linePresenter.autoAdvanceDelay = 0f;
        linePresenter.fadeDownDuration = optionsAreNext ? 0f : fadeDownDuration;
        continueButton.SetActive(!optionsAreNext);
        return YarnTask.CompletedTask;
    }

    public override async YarnTask<DialogueOption> RunOptionsAsync(DialogueOption[] options, LineCancellationToken token)
    {
        continueButton.SetActive(false);
        linePresenter.canvasGroup.alpha = 1f;
        linePresenter.lineText.maxVisibleCharacters = int.MaxValue;

        await YarnTask.WaitUntilCanceled(token.NextContentToken).SuppressCancellationThrow();

        linePresenter.canvasGroup.alpha = 0f;
        return null;
    }
}