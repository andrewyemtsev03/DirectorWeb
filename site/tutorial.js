const copyButton = document.querySelector('.message button');
const promptText = document.querySelector('#prompt');
const feedback = document.querySelector('[role="status"]');

if (navigator.clipboard?.writeText) {
  copyButton.hidden = false;
  copyButton.addEventListener('click', async () => {
    try {
      await navigator.clipboard.writeText(promptText.textContent);
      feedback.textContent = 'Copied. Paste it into Director AI.';
    } catch {
      window.getSelection().selectAllChildren(promptText);
      feedback.textContent = 'Use your device’s Copy command on the selected message.';
    }
  });
}
