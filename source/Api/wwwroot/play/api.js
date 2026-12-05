// Thin fetch wrapper. Every call returns { status, body }; status 0 means the server could not be reached.

async function call(method, path, body) {
  try {
    const response = await fetch(path, {
      method,
      headers: body === undefined ? {} : { 'Content-Type': 'application/json' },
      body: body === undefined ? undefined : JSON.stringify(body),
    });
    let json = null;
    try { json = await response.json(); } catch { /* empty or non-JSON body */ }
    return { status: response.status, body: json };
  } catch {
    return { status: 0, body: null };
  }
}

export const createRun = (seed) =>
  call('POST', '/api/sessions', seed === undefined ? { boardId: 'emberdeep' } : { boardId: 'emberdeep', seed });
export const getRun = (id) => call('GET', `/api/sessions/${encodeURIComponent(id)}`);
export const act = (id, action) => call('POST', `/api/sessions/${encodeURIComponent(id)}/actions`, action);
export const askHint = (id) => call('POST', `/api/sessions/${encodeURIComponent(id)}/hint`, {});
