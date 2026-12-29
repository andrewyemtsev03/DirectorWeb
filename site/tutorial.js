const copyButton = document.querySelector('.message button');
const promptText = document.querySelector('#prompt');
const feedback = document.querySelector('[role="status"]');

if (navigator.clipboard?.writeText) {
  copyButton.hidden = false;
  copyButton.addEventListener('click', async () => {
    try {
      await navigator.clipboard.writeText(promptText.textContent);
      feedback.textContent = 'Copied. Paste it into Project brief.';
    } catch {
      window.getSelection().selectAllChildren(promptText);
      feedback.textContent = 'Copy the selected message, then paste it into Project brief.';
    }
  });
}
