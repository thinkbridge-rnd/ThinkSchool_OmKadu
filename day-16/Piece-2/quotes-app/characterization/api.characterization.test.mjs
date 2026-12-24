// Characterization tests: they call the REAL running QuotesApi and record what it does TODAY.
// No mocks. Start the API first (http://localhost:5158), then run:  npm run test:characterization
//
// They use Node's built-in test runner and fetch, so no extra dependency is needed.
import assert from 'node:assert/strict';
import { before, describe, it } from 'node:test';

const BASE = process.env.API_BASE ?? 'http://localhost:5158';

// One fixed test account: register returns 409 on later runs, and we simply log in.
const TEST_EMAIL = 'characterization@example.com';
const TEST_PASSWORD = 'Passw0rd!x';

async function getJson(path) {
  const response = await fetch(BASE + path);
  const text = await response.text();
  return { response, text, body: text ? JSON.parse(text) : null };
}

// Logs in (registering the test account the first time) and returns the access token.
async function getToken() {
  const credentials = JSON.stringify({ email: TEST_EMAIL, password: TEST_PASSWORD });
  const headers = { 'Content-Type': 'application/json' };
  await fetch(`${BASE}/api/auth/register`, { method: 'POST', headers, body: credentials }); // 201 or 409
  const login = await fetch(`${BASE}/api/auth/login`, { method: 'POST', headers, body: credentials });
  assert.equal(login.status, 200, 'login must succeed to test POST');
  return (await login.json()).access_token;
}

describe('GET /api/quotes (list)', () => {
  it('returns 200 with a plain JSON array (no pagination envelope)', async () => {
    const { response, body } = await getJson('/api/quotes?page=1&size=10');
    assert.equal(response.status, 200);
    assert.match(response.headers.get('content-type'), /application\/json/);
    assert.ok(Array.isArray(body), 'the body is an array, not { items, total, ... }');
    assert.ok(body.length <= 10, 'size=10 returns at most 10 quotes');
  });

  it('every quote has the real field names and types', async () => {
    const { body } = await getJson('/api/quotes?page=1&size=10');
    for (const quote of body) {
      assert.deepEqual(Object.keys(quote).sort(), ['author', 'createdAt', 'id', 'ownerId', 'text']);
      assert.equal(typeof quote.id, 'number');
      assert.equal(typeof quote.author, 'string');
      assert.equal(typeof quote.text, 'string');
      assert.equal(typeof quote.createdAt, 'string');
      assert.ok(quote.ownerId === null || typeof quote.ownerId === 'string');
    }
  });

  it('paging works through ?page= and ?size=', async () => {
    const { body } = await getJson('/api/quotes?page=1&size=1');
    assert.ok(body.length <= 1);
  });
});

describe('GET /api/quotes with invalid paging -> ValidationProblemDetails', () => {
  for (const query of ['page=0&size=10', 'page=1&size=101', 'page=1&size=0']) {
    it(`?${query} returns 400 application/problem+json`, async () => {
      const { response, body } = await getJson(`/api/quotes?${query}`);
      assert.equal(response.status, 400);
      assert.match(response.headers.get('content-type'), /application\/problem\+json/);
      assert.equal(body.status, 400);
      assert.equal(body.title, 'One or more validation errors occurred.');
      assert.equal(typeof body.type, 'string');
      // The error key is "page/size" (the API reports both under one key).
      assert.deepEqual(body.errors, {
        'page/size': ['Page must be at least 1 and size must be between 1 and 100.'],
      });
    });
  }
});

describe('GET /api/quotes/{id} for a missing quote', () => {
  it('returns 404 with an EMPTY body (not ProblemDetails)', async () => {
    const { response, text } = await getJson('/api/quotes/999999999');
    assert.equal(response.status, 404);
    assert.equal(text, '');
  });
});

describe('POST /api/quotes', () => {
  let token;
  before(async () => {
    token = await getToken();
  });

  const post = (body, headers = {}) =>
    fetch(`${BASE}/api/quotes`, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json', ...headers },
      body: JSON.stringify(body),
    });

  it('without a token returns 401 with an EMPTY body', async () => {
    const response = await post({ author: 'Alice', text: 'Hello world' });
    assert.equal(response.status, 401);
    assert.equal(await response.text(), '');
  });

  it('with a token and empty fields returns 400 ValidationProblemDetails (required)', async () => {
    const response = await post({ author: '', text: '' }, { Authorization: `Bearer ${token}` });
    const body = await response.json();
    assert.equal(response.status, 400);
    assert.match(response.headers.get('content-type'), /application\/problem\+json/);
    assert.equal(body.status, 400);
    assert.equal(body.title, 'One or more validation errors occurred.');
    // Keys are PascalCase ("Author"), but the JSON request fields are camelCase ("author").
    assert.deepEqual(body.errors, {
      Author: ['Author is required.'],
      Text: ['Quote text is required.'],
    });
  });

  it('with a token and too-short fields returns 400 with the length messages', async () => {
    const response = await post({ author: 'a', text: 'b' }, { Authorization: `Bearer ${token}` });
    const body = await response.json();
    assert.equal(response.status, 400);
    assert.deepEqual(body.errors, {
      Author: ['The field Author must be a string with a minimum length of 2 and a maximum length of 100.'],
      Text: ['The field Text must be a string with a minimum length of 5 and a maximum length of 500.'],
    });
  });
});
