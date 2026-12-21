const API_BASE = import.meta.env.VITE_API_BASE || '';

async function request(path, options = {}) {
  const res = await fetch(`${API_BASE}${path}`, {
    headers: { 'Content-Type': 'application/json', ...(options.headers || {}) },
    ...options,
  });

  const text = await res.text();
  let data = null;
  if (text) {
    try { data = JSON.parse(text); } catch { data = { message: text }; }
  }

  if (!res.ok) {
    const message = (data && data.message) || `Request failed (${res.status})`;
    const error = new Error(message);
    error.status = res.status;
    error.data = data;
    throw error;
  }
  return data;
}

export const api = {
  getLeads: (params = {}) => {
    const q = new URLSearchParams();
    if (params.search) q.set('search', params.search);
    if (params.status && params.status !== 'All') q.set('status', params.status);
    q.set('page', params.page || 1);
    q.set('pageSize', params.pageSize || 20);
    return request(`/api/leads?${q.toString()}`);
  },
  getStats: () => request('/api/leads/stats'),
  getLead: (id) => request(`/api/leads/${id}`),
  createLead: (payload) => request('/api/leads', { method: 'POST', body: JSON.stringify(payload) }),
  updateLead: (id, payload) => request(`/api/leads/${id}`, { method: 'PUT', body: JSON.stringify(payload) }),
  deleteLead: (id) => request(`/api/leads/${id}`, { method: 'DELETE' }),
  getActivities: (id) => request(`/api/leads/${id}/activities`),
  generateAi: (id) => request(`/api/leads/${id}/ai-insight`, { method: 'POST' }),
  enrichCompany: (domain) => request(`/api/enrichment/company?domain=${encodeURIComponent(domain)}`),
  health: () => request('/health'),
};

export const LEAD_STATUSES = ['New', 'Contacted', 'Qualified', 'Closed'];
export const LEAD_SOURCES = ['Website', 'Referral', 'LinkedIn', 'Email', 'Phone', 'Other'];
export const LEAD_CATEGORIES = ['Hot', 'Warm', 'Cold'];
