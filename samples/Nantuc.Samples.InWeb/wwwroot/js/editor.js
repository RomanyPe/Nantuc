export function attachEditorHandlers(textarea, highlight) {
    if (!textarea || !highlight) {
        return { dispose: () => { } };
    }

    const onScroll = () => {
        highlight.scrollTop = textarea.scrollTop;
        highlight.scrollLeft = textarea.scrollLeft;
    };

    const onKeyDown = (e) => {
        if (e.key !== 'Tab') return;

        e.preventDefault();

        const start = textarea.selectionStart;
        const end = textarea.selectionEnd;

        textarea.value =
            textarea.value.substring(0, start) +
            '    ' +
            textarea.value.substring(end);

        const newPos = start + 4;
        textarea.selectionStart = textarea.selectionEnd = newPos;

        // Уведомляем Blazor, чтобы сработал @bind:event="oninput"
        textarea.dispatchEvent(new Event('input', { bubbles: true }));
    };

    textarea.addEventListener('scroll', onScroll);
    textarea.addEventListener('keydown', onKeyDown);

    return {
        dispose: () => {
            textarea.removeEventListener('scroll', onScroll);
            textarea.removeEventListener('keydown', onKeyDown);
        }
    };
}