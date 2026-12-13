/* Appointment assistant chat widget (Views/Shared/_Assistant.cshtml). Uses App.post from site.js. */
document.addEventListener('DOMContentLoaded', function () {
    'use strict';
    const fab = document.getElementById('assistantFab');
    const panel = document.getElementById('assistantPanel');
    if (!fab || !panel) return;

    const messages = document.getElementById('assistantMessages');
    const form = document.getElementById('assistantForm');
    const input = document.getElementById('assistantText');
    const labels = { AI: 'AI answer · Gemini', FAQ: 'Clinic FAQ' };
    let busy = false;

    function toggle(open) {
        panel.hidden = !open;
        fab.setAttribute('aria-expanded', String(open));
        (open ? input : fab).focus();
    }

    // textContent (never innerHTML), so neither a question nor an AI answer can inject markup.
    function addMessage(text, who, source) {
        const div = document.createElement('div');
        div.className = 'assistant-msg ' + who;
        div.textContent = text;
        if (labels[source]) {
            const label = document.createElement('span');
            label.className = 'assistant-source';
            label.textContent = labels[source];
            div.appendChild(label);
        }
        messages.appendChild(div);
        messages.scrollTop = messages.scrollHeight;
        return div;
    }

    function errorText(err) {
        if (err && err.status === 429) return 'You have sent a lot of questions. Please wait a minute and try again.';
        if (err && err.status === 400 && err.message) return err.message;
        return 'Sorry, I could not answer that. Please refresh the page and try again.';
    }

    async function ask(question) {
        if (!question || busy) return;
        busy = true;
        addMessage(question, 'user');
        const typing = addMessage('Typing…', 'bot typing');
        try {
            const reply = await App.post('/Assistant/Ask', { message: question });
            if (!reply.answer) throw {}; // e.g. the session ended and the sign-in page came back
            typing.remove();
            addMessage(reply.answer, 'bot', reply.source);
        } catch (err) {
            typing.remove();
            addMessage(errorText(err), 'bot');
        } finally {
            busy = false;
            if (!panel.hidden) input.focus();
        }
    }

    fab.addEventListener('click', () => toggle(panel.hidden));
    document.getElementById('assistantClose').addEventListener('click', () => toggle(false));
    panel.addEventListener('keydown', e => { if (e.key === 'Escape') toggle(false); });
    form.addEventListener('submit', e => {
        e.preventDefault();
        const question = input.value.trim();
        if (!question || busy) return;
        input.value = '';
        ask(question);
    });
    messages.addEventListener('click', e => {
        const chip = e.target.closest('.assistant-chip');
        if (chip) ask(chip.dataset.question);
    });
});
