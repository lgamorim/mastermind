// The game's localStorage helpers. Only one game page is open at a time, so one watcher
// is enough.
let stopWatching = null;

window.mastermindStorage = {
    // Writes several localStorage entries as one: every entry or none. If the browser
    // refuses one (quota, blocked storage), the entries already written go back to what
    // they were and the error is passed on, so the saved game and the stats it changed
    // can never disagree.
    setItems: (entries) => {
        const previous = entries.map(([key]) => [key, localStorage.getItem(key)]);
        try {
            for (const [key, value] of entries) {
                localStorage.setItem(key, value);
            }
        } catch (error) {
            for (const [key, value] of previous) {
                if (value === null) {
                    localStorage.removeItem(key);
                } else {
                    localStorage.setItem(key, value);
                }
            }
            throw error;
        }
    },

    // Calls the page when another tab writes one of the given entries, or clears storage
    // (a null key). The browser fires "storage" only in the other tabs of the same site.
    watch: (listener, keys) => {
        stopWatching?.();
        const onStorage = (event) => {
            if (event.storageArea === localStorage && (event.key === null || keys.includes(event.key))) {
                listener.invokeMethodAsync('OnStoredStateChanged');
            }
        };
        window.addEventListener('storage', onStorage);
        stopWatching = () => window.removeEventListener('storage', onStorage);
    },

    unwatch: () => {
        stopWatching?.();
        stopWatching = null;
    },
};
