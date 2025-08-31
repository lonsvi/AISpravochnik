document.addEventListener('DOMContentLoaded', () => {
    const searchButton = document.getElementById('search-button');
    const backButton = document.getElementById('back-button');

    if (searchButton) {
        searchButton.addEventListener('click', async () => {
            const query = document.getElementById('search-input').value.trim();
            if (query) {
                // Отправка запроса в C#
                await window.chrome.webview.postMessage(JSON.stringify({ action: 'search', query }));
                // Переход на страницу результатов
                window.location.href = 'results.html';
            }
        });
    }

    if (backButton) {
        backButton.addEventListener('click', () => {
            window.location.href = 'index.html';
        });
    }
});