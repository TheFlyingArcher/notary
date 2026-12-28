// Run with: node --test src/test/js/idle-core.test.mjs
import { beforeEach, describe, it } from 'node:test';
import assert from 'node:assert/strict';
import { activityKey, createIdleTracker, reportIntervalMs } from '../../web/wwwroot/js/idle-core.js';

const idleMs = 300000;
const countdownMs = 60000;

let time;
let storage;

function createStorage() {
    const items = new Map();
    return {
        getItem: key => items.get(key) ?? null,
        setItem: (key, value) => items.set(key, value)
    };
}

function createTab(sessionId = 'session-1') {
    return createIdleTracker({ sessionId, idleMs, countdownMs, now: () => time, storage });
}

function startTab(sessionId) {
    const tab = createTab(sessionId);
    tab.start();
    return tab;
}

beforeEach(() => {
    time = 1000000;
    storage = createStorage();
});

describe('prompt and expiry', () => {
    it('is active until the idle period has passed', () => {
        const tab = startTab();
        time += idleMs - 1;

        assert.equal(tab.status().phase, 'active');
    });

    it('prompts after the idle period, counting down', () => {
        const tab = startTab();
        time += idleMs + 15000;

        assert.deepEqual(tab.status(), { phase: 'prompting', remainingMs: countdownMs - 15000 });
    });

    it('expires when the countdown ends', () => {
        const tab = startTab();
        time += idleMs + countdownMs;

        assert.equal(tab.status().phase, 'expired');
    });

    it('restarts the idle period on activity', () => {
        const tab = startTab();
        time += idleMs - 1000;
        tab.activity();
        time += idleMs - 1000;

        assert.equal(tab.status().phase, 'active');
    });

    it('ignores input while prompting', () => {
        const tab = startTab();
        time += idleMs + 1000;

        assert.equal(tab.activity().phase, 'prompting');
    });

    it('does not let the input that wakes a sleeping computer count', () => {
        const tab = startTab();
        time += 8 * 60 * 60 * 1000;

        assert.equal(tab.activity().phase, 'expired');
        assert.equal(tab.stayActive().phase, 'expired');
    });

    it('clears the prompt on "Yes"', () => {
        const tab = startTab();
        time += idleMs + 1000;

        assert.equal(tab.stayActive().phase, 'active');
    });
});

describe('across tabs', () => {
    it('keeps a quiet tab active while another is used', () => {
        const quiet = startTab();
        const used = startTab();
        time += idleMs - 1000;
        used.activity();
        time += 2000;

        assert.equal(quiet.status().phase, 'active');
    });

    it('clears the prompt everywhere on "Yes" in one tab', () => {
        const first = startTab();
        const second = startTab();
        time += idleMs + 1000;
        second.stayActive();

        assert.equal(first.status().phase, 'active');
    });

    it('does not clear a prompt by opening another tab', () => {
        const first = startTab();
        time += idleMs + 1000;

        assert.equal(createTab().start().phase, 'prompting');
        assert.equal(first.status().phase, 'prompting');
    });

    it('logs out a page restored after the deadline', () => {
        startTab();
        time += idleMs + countdownMs + 1000;

        assert.equal(createTab().start().phase, 'expired');
    });

    it('ignores what an earlier sign-in left behind', () => {
        startTab('session-1');
        time += 24 * 60 * 60 * 1000;

        assert.equal(createTab('session-2').start().phase, 'active');
    });

    it('copes with unreadable and unwritable storage', () => {
        storage = { getItem: () => 'not json', setItem: () => { throw new Error('full'); } };
        const tab = startTab();
        time += idleMs;

        assert.equal(tab.status().phase, 'prompting');
    });

    it('shares the time of the last activity', () => {
        startTab();

        assert.deepEqual(JSON.parse(storage.getItem(activityKey)), { session: 'session-1', at: time });
    });
});

describe('reporting to the server', () => {
    it('reports a page load at once', () => {
        assert.equal(startTab().takeReport(), true);
    });

    it('reports at most once an interval, then catches up', () => {
        const tab = startTab();
        tab.takeReport();
        time += 1000;
        tab.activity();

        assert.equal(tab.takeReport(), false);
        time += reportIntervalMs;
        assert.equal(tab.takeReport(), true);
        time += reportIntervalMs;
        assert.equal(tab.takeReport(), false);
    });

    it('reports "Yes" at once', () => {
        const tab = startTab();
        tab.takeReport();
        time += 1000;
        tab.stayActive();

        assert.equal(tab.takeReport(), true);
    });

    it('retries a failed report after the interval', () => {
        const tab = startTab();
        tab.takeReport();
        tab.reportFailed();

        assert.equal(tab.takeReport(), false);
        time += reportIntervalMs;
        assert.equal(tab.takeReport(), true);
    });

    it('reports nothing once expired', () => {
        const tab = startTab();
        time += idleMs + countdownMs;

        assert.equal(tab.takeReport(), false);
    });
});
