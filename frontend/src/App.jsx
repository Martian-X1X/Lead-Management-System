import React, { useEffect, useMemo, useState } from 'react';
import { api, LEAD_SOURCES, LEAD_STATUSES } from './api/client.js';
import { extractDomain, formatDate, formatDateTime, initials } from './utils.js';

const EMPTY_FORM = { fullName: '', email: '', company: '', phone: '', message: '', source: 'Website', status: 'New', estimatedValue: '' };

function toForm(lead) {
  return {
    fullName: lead.fullName || '',
    email: lead.email || '',
    company: lead.company || '',
    phone: lead.phone || '',
    message: lead.message || '',
    source: lead.source || 'Website',
    status: lead.status || 'New',
    estimatedValue: lead.estimatedValue ?? '',
  };
}

function toPayload(form) {
  return {
    fullName: form.fullName.trim(),
    email: form.email.trim(),
    company: form.company.trim() || null,
    phone: form.phone.trim() || null,
    message: form.message.trim() || null,
    source: form.source,
    status: form.status,
    estimatedValue: form.estimatedValue === '' ? null : Number(form.estimatedValue),
  };
}

function validateForm(form) {
  const errors = {};
  if (!form.fullName.trim() || form.fullName.trim().length < 2) errors.fullName = 'Full name is required.';
  if (!form.email.trim()) errors.email = 'Email is required.';
  else if (!/^[^@\s]+@[^@\s]+\.[^@\s]+$/.test(form.email.trim())) errors.email = 'Enter a valid email address.';
  if (form.phone && form.phone.trim().length > 40) errors.phone = 'Phone is too long.';
  if (form.estimatedValue !== '' && Number(form.estimatedValue) < 0) errors.estimatedValue = 'Value cannot be negative.';
  if (form.message && form.message.length > 4000) errors.message = 'Message is too long.';
  return errors;
}

function StatusBadge({ status }) {
  const key = String(status || 'new').toLowerCase();
  return <span className={`badge badge-${key}`}>{status}</span>;
}

function CategoryBadge({ category }) {
  if (!category) return <span className="badge badge-new">Unscored</span>;
  const key = String(category).toLowerCase();
  return <span className={`badge badge-cat-${key}`}>{category}</span>;
}

function StatCard({ label, value, meta }) {
  return (
    <div className="stat-card">
      <div className="stat-label">{label}</div>
      <div className="stat-value">{value}</div>
      {meta ? <div className="stat-meta">{meta}</div> : null}
    </div>
  );
}

function LeadFormModal({ open, title, subtitle, initial, onClose, onSubmit, busy }) {
  const [form, setForm] = useState(initial || EMPTY_FORM);
  const [errors, setErrors] = useState({});
  const [submitError, setSubmitError] = useState('');
  const [enriching, setEnriching] = useState(false);
  const [enrichMsg, setEnrichMsg] = useState(null);

  useEffect(() => {
    if (open) {
      setForm(initial || EMPTY_FORM);
      setErrors({});
      setSubmitError('');
      setEnrichMsg(null);
    }
  }, [open, initial]);

  if (!open) return null;

  function setField(name, value) {
    setForm((f) => ({ ...f, [name]: value }));
    setErrors((e) => ({ ...e, [name]: undefined }));
  }

  async function handleEnrich() {
    const domain = extractDomain(form.email) || extractDomain(form.company);
    if (!domain) {
      setEnrichMsg({ type: 'error', text: 'Enter an email or company domain first.' });
      return;
    }
    setEnriching(true);
    setEnrichMsg(null);
    try {
      const data = await api.enrichCompany(domain);
      setForm((f) => ({
        ...f,
        company: f.company || data.name || f.company,
        message: f.message || [data.industry ? `Industry: ${data.industry}` : null, data.location ? `Location: ${data.location}` : null, data.employeeCount ? `Employees: ${data.employeeCount}` : null].filter(Boolean).join('. '),
      }));
      setEnrichMsg({ type: 'success', text: `Enriched via ${data.provider}: ${data.name || domain}${data.location ? ` (${data.location})` : ''}.` });
    } catch (err) {
      setEnrichMsg({ type: 'error', text: err.message || 'Enrichment failed.' });
    } finally {
      setEnriching(false);
    }
  }

  async function handleSubmit(e) {
    e.preventDefault();
    setSubmitError('');
    const nextErrors = validateForm(form);
    setErrors(nextErrors);
    if (Object.keys(nextErrors).length > 0) return;
    try {
      await onSubmit(toPayload(form));
    } catch (err) {
      setSubmitError(err.message || 'Something went wrong.');
    }
  }

  return (
    <div className="modal-backdrop" onMouseDown={(e) => { if (e.target === e.currentTarget) onClose(); }}>
      <div className="modal" role="dialog" aria-modal="true" aria-label={title}>
        <div className="modal-header">
          <div>
            <h2>{title}</h2>
            {subtitle ? <p>{subtitle}</p> : null}
          </div>
          <button className="btn btn-ghost" onClick={onClose} aria-label="Close">Close</button>
        </div>
        <form onSubmit={handleSubmit}>
          <div className="modal-body">
            {submitError ? <div className="inline-banner error">{submitError}</div> : null}
            {enrichMsg ? <div className={`inline-banner ${enrichMsg.type === 'error' ? 'error' : 'success'}`}>{enrichMsg.text}</div> : null}
            <div className="form-grid">
              <div className="field">
                <label htmlFor="fullName">Full name *</label>
                <input id="fullName" className="input" value={form.fullName} onChange={(e) => setField('fullName', e.target.value)} placeholder="Jane Doe" maxLength={120} />
                {errors.fullName ? <div className="field-error">{errors.fullName}</div> : null}
              </div>
              <div className="field">
                <label htmlFor="email">Email *</label>
                <input id="email" className="input" type="email" value={form.email} onChange={(e) => setField('email', e.target.value)} placeholder="jane@company.com" maxLength={256} />
                {errors.email ? <div className="field-error">{errors.email}</div> : null}
              </div>
              <div className="field">
                <label htmlFor="company">Company</label>
                <div className="input-row">
                  <input id="company" className="input" value={form.company} onChange={(e) => setField('company', e.target.value)} placeholder="Acme Inc. or acme.com" maxLength={160} />
                  <button type="button" className="btn" onClick={handleEnrich} disabled={enriching}>{enriching ? 'Enriching...' : 'Enrich'}</button>
                </div>
                <div className="field-hint">Third-party enrichment (AbstractAPI) by domain. Server-side key; no secrets in browser.</div>
              </div>
              <div className="field">
                <label htmlFor="phone">Phone</label>
                <input id="phone" className="input" value={form.phone} onChange={(e) => setField('phone', e.target.value)} placeholder="+1 555 0100" maxLength={40} />
                {errors.phone ? <div className="field-error">{errors.phone}</div> : null}
              </div>
              <div className="field">
                <label htmlFor="source">Source</label>
                <select id="source" className="select" value={form.source} onChange={(e) => setField('source', e.target.value)}>
                  {LEAD_SOURCES.map((s) => <option key={s} value={s}>{s}</option>)}
                </select>
              </div>
              <div className="field">
                <label htmlFor="status">Status</label>
                <select id="status" className="select" value={form.status} onChange={(e) => setField('status', e.target.value)}>
                  {LEAD_STATUSES.map((s) => <option key={s} value={s}>{s}</option>)}
                </select>
              </div>
              <div className="field full">
                <label htmlFor="message">Message / inquiry</label>
                <textarea id="message" className="textarea" value={form.message} onChange={(e) => setField('message', e.target.value)} placeholder="What is the lead asking for?" maxLength={4000} />
                <div className="field-hint">Used by AI to categorize the lead and recommend the next action.</div>
                {errors.message ? <div className="field-error">{errors.message}</div> : null}
              </div>
            </div>
          </div>
          <div className="modal-footer">
            <button type="button" className="btn" onClick={onClose} disabled={busy}>Cancel</button>
            <button type="submit" className="btn btn-primary" disabled={busy}>{busy ? 'Saving...' : 'Save lead'}</button>
          </div>
        </form>
      </div>
    </div>
  );
}

export default function App() {
  const [leads, setLeads] = useState([]);
  const [total, setTotal] = useState(0);
  const [stats, setStats] = useState(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState('');
  const [notice, setNotice] = useState('');
  const [search, setSearch] = useState('');
  const [statusFilter, setStatusFilter] = useState('All');
  const [selectedId, setSelectedId] = useState(null);
  const [selectedLead, setSelectedLead] = useState(null);
  const [activities, setActivities] = useState([]);
  const [detailLoading, setDetailLoading] = useState(false);
  const [modalOpen, setModalOpen] = useState(false);
  const [editingLead, setEditingLead] = useState(null);
  const [saving, setSaving] = useState(false);
  const [aiLoading, setAiLoading] = useState(false);
  const [confirmDelete, setConfirmDelete] = useState(false);

  async function loadLeads({ keepSelection = true } = {}) {
    setLoading(true);
    setError('');
    try {
      const [listRes, statsRes] = await Promise.all([
        api.getLeads({ search, status: statusFilter, page: 1, pageSize: 50 }),
        api.getStats(),
      ]);
      setLeads(listRes.items || []);
      setTotal(listRes.total || 0);
      setStats(statsRes);
      const nextSelected = keepSelection && selectedId && (listRes.items || []).some((l) => l.id === selectedId)
        ? selectedId
        : ((listRes.items || [])[0]?.id || null);
      setSelectedId(nextSelected);
      if (!nextSelected) { setSelectedLead(null); setActivities([]); }
    } catch (err) {
      setError(err.message || 'Failed to load leads.');
    } finally {
      setLoading(false);
    }
  }

  async function loadDetail(id) {
    if (!id) return;
    setDetailLoading(true);
    try {
      const [lead, acts] = await Promise.all([api.getLead(id), api.getActivities(id)]);
      setSelectedLead(lead);
      setActivities(acts || []);
    } catch (err) {
      setError(err.message || 'Failed to load lead details.');
    } finally {
      setDetailLoading(false);
    }
  }

  useEffect(() => { loadLeads({ keepSelection: false }); }, []);
  useEffect(() => { const t = setTimeout(() => { loadLeads({ keepSelection: true }); }, 250); return () => clearTimeout(t); }, [search, statusFilter]);
  useEffect(() => { if (selectedId) loadDetail(selectedId); }, [selectedId]);

  const statusCounts = stats?.byStatus || {};
  const categoryCounts = stats?.byCategory || {};

  function openCreate() { setEditingLead(null); setModalOpen(true); }
  function openEdit(lead) { setEditingLead(lead); setModalOpen(true); }

  async function handleSave(payload) {
    setSaving(true);
    setNotice('');
    try {
      if (editingLead) {
        const updated = await api.updateLead(editingLead.id, payload);
        setNotice('Lead updated.');
        setModalOpen(false);
        setSelectedId(updated.id);
        await loadLeads();
        await loadDetail(updated.id);
      } else {
        const created = await api.createLead(payload);
        setNotice('Lead created. AI analysis ran automatically (or use "Run AI analysis").');
        setModalOpen(false);
        setSelectedId(created.id);
        await loadLeads();
        await loadDetail(created.id);
      }
    } finally {
      setSaving(false);
    }
  }

  async function handleDelete() {
    if (!selectedLead) return;
    setNotice('');
    try {
      await api.deleteLead(selectedLead.id);
      setNotice('Lead deleted.');
      setConfirmDelete(false);
      setSelectedId(null);
      setSelectedLead(null);
      await loadLeads({ keepSelection: false });
    } catch (err) {
      setError(err.message || 'Failed to delete lead.');
    }
  }

  async function handleGenerateAi() {
    if (!selectedLead) return;
    setAiLoading(true);
    setNotice('');
    try {
      const insight = await api.generateAi(selectedLead.id);
      setNotice(`AI analysis complete (${insight.provider}): ${insight.category}.`);
      await loadDetail(selectedLead.id);
      await loadLeads();
    } catch (err) {
      setError(err.message || 'Failed to run AI analysis.');
    } finally {
      setAiLoading(false);
    }
  }

  const visibleCountLabel = useMemo(() => loading ? 'Loading...' : `${total} lead${total === 1 ? '' : 's'}`, [loading, total]);

  return (
    <div className="app-shell">
      <div className="topbar">
        <div className="brand-block">
          <div className="brand-kicker">Sales Operations</div>
          <h1>Lead Management System</h1>
          <p>Capture inbound leads, manage status, enrich company data, and review AI-generated prioritization (Hot/Warm/Cold) with recommended next actions.</p>
        </div>
        <div className="topbar-actions">
          <span className="env-pill"><span className="dot" aria-hidden="true"></span>API connected</span>
          <button className="btn" onClick={() => loadLeads()} disabled={loading}>Refresh</button>
          <button className="btn btn-primary" onClick={openCreate}>+ New lead</button>
        </div>
      </div>

      {error ? <div className="inline-banner error" style={{ marginBottom: 16 }}>{error}</div> : null}
      {notice ? <div className="inline-banner success" style={{ marginBottom: 16 }}>{notice}</div> : null}

      <div className="stats-grid">
        <StatCard label="Total leads" value={stats ? stats.total : 'â€”'} meta="All records" />
        <StatCard label="New" value={statusCounts.New ?? 'â€”'} meta="Needs review" />
        <StatCard label="Hot" value={categoryCounts.Hot ?? 'â€”'} meta="AI: high intent" />
        <StatCard label="Warm" value={categoryCounts.Warm ?? 'â€”'} meta="AI: moderate intent" />
        <StatCard label="Cold" value={categoryCounts.Cold ?? 'â€”'} meta="AI: low intent" />
      </div>

      <div className="workspace">
        <section className="panel">
          <div className="panel-header">
            <div>
              <h2 className="panel-title">Lead Inbox</h2>
              <p className="panel-sub">{visibleCountLabel}{statusFilter !== 'All' ? ` Â· filtered by ${statusFilter}` : ''}</p>
            </div>
            <div className="toolbar">
              <input className="input search-input" placeholder="Search name, email, company..." value={search} onChange={(e) => setSearch(e.target.value)} />
              <select className="select filter-select" value={statusFilter} onChange={(e) => setStatusFilter(e.target.value)}>
                <option value="All">All statuses</option>
                {LEAD_STATUSES.map((s) => <option key={s} value={s}>{s}</option>)}
              </select>
            </div>
          </div>

          <div className="table-wrap">
            <table>
              <thead>
                <tr>
                  <th>Lead</th>
                  <th>Status</th>
                  <th>AI category</th>
                  <th>Score</th>
                  <th>Created</th>
                </tr>
              </thead>
              <tbody>
                {!loading && leads.length === 0 ? (
                  <tr>
                    <td colSpan={5}>
                      <div className="empty-state">
                        <h3>No leads found</h3>
                        <p>{search || statusFilter !== 'All' ? 'Try adjusting your search or filter.' : 'Create your first lead to get started.'}</p>
                      </div>
                    </td>
                  </tr>
                ) : leads.map((lead) => (
                  <tr key={lead.id} className={lead.id === selectedId ? 'selected' : ''} onClick={() => setSelectedId(lead.id)} style={{ cursor: 'pointer' }}>
                    <td>
                      <div className="cell-main">
                        <div className="avatar">{initials(lead.fullName)}</div>
                        <div>
                          <div className="cell-name">{lead.fullName}</div>
                          <div className="cell-sub">{lead.email}{lead.company ? ` Â· ${lead.company}` : ''}</div>
                        </div>
                      </div>
                    </td>
                    <td><StatusBadge status={lead.status} /></td>
                    <td><CategoryBadge category={lead.aiCategory} /></td>
                    <td className="num">{lead.aiScore ?? 'â€”'}</td>
                    <td className="muted">{formatDate(lead.createdAtUtc)}</td>
                  </tr>
                ))}
              </tbody>
            </table>
            {loading ? <div className="loading-line" style={{ padding: '16px 20px' }}>Loading leads...</div> : null}
          </div>
        </section>

        <aside className="panel">
          {!selectedLead && !detailLoading ? (
            <div className="empty-state" style={{ padding: '60px 24px' }}>
              <h3>No lead selected</h3>
              <p>Select a lead from the list to view details.</p>
            </div>
          ) : (
            <div className="detail-stack">
              <div className="detail-block">
                <div className="detail-top">
                  <div>
                    <p className="panel-sub" style={{ margin: 0, marginBottom: 6 }}>Lead details</p>
                    <h2 className="detail-name">{selectedLead?.fullName || 'Loading...'}</h2>
                    <p className="detail-company">{selectedLead?.company || 'No company'}</p>
                  </div>
                  {selectedLead ? <StatusBadge status={selectedLead.status} /> : null}
                </div>

                {selectedLead ? (
                  <div className="kv-grid">
                    <div className="kv-label">Email</div><div className="kv-value"><a href={`mailto:${selectedLead.email}`}>{selectedLead.email}</a></div>
                    <div className="kv-label">Phone</div><div className="kv-value">{selectedLead.phone || 'â€”'}</div>
                    <div className="kv-label">Source</div><div className="kv-value">{selectedLead.source}</div>
                    <div className="kv-label">Message</div><div className="kv-value">{selectedLead.message || 'â€”'}</div>
                    <div className="kv-label">Created</div><div className="kv-value">{formatDate(selectedLead.createdAtUtc)}</div>
                  </div>
                ) : <div className="loading-line">Loading details...</div>}

                {selectedLead ? (
                  <div style={{ display: 'flex', gap: 8, marginTop: 16, flexWrap: 'wrap' }}>
                    <button className="btn btn-sm" onClick={() => openEdit(selectedLead)}>Edit</button>
                    <button className="btn btn-sm" onClick={handleGenerateAi} disabled={aiLoading}>{aiLoading ? 'Analyzing...' : 'Run AI analysis'}</button>
                    <button className="btn btn-sm btn-danger" onClick={() => setConfirmDelete(true)}>Delete</button>
                  </div>
                ) : null}

                {confirmDelete && selectedLead ? (
                  <div className="inline-banner error" style={{ marginTop: 12 }}>
                    <div style={{ display: 'flex', justifyContent: 'space-between', gap: 12, alignItems: 'center', flexWrap: 'wrap' }}>
                      <span>Delete <strong>{selectedLead.fullName}</strong>? This cannot be undone.</span>
                      <span style={{ display: 'flex', gap: 8 }}>
                        <button className="btn btn-sm" onClick={() => setConfirmDelete(false)}>Cancel</button>
                        <button className="btn btn-sm btn-danger" onClick={handleDelete}>Delete</button>
                      </span>
                    </div>
                  </div>
                ) : null}
              </div>

              <div className="detail-block">
                <h3>AI analysis</h3>
                {selectedLead?.aiSummary ? (
                  <div className="ai-card">
                    <div style={{ display: 'flex', gap: 8, alignItems: 'center', marginBottom: 10, flexWrap: 'wrap' }}>
                      <CategoryBadge category={selectedLead.aiCategory} />
                      <span className="score-pill">Score: {selectedLead.aiScore ?? 'â€”'}/100</span>
                    </div>
                    <p><strong>Summary:</strong> {selectedLead.aiSummary}</p>
                    <p><strong>Recommended next action:</strong> {selectedLead.aiRecommendedNextAction || 'â€”'}</p>
                    <div className="ai-meta">
                      <span className="muted-note">Structured JSON from AI service (OpenAI when configured; safe local fallback otherwise).</span>
                    </div>
                  </div>
                ) : (
                  <p className="muted-note">No AI analysis yet. New leads are analyzed automatically on create; you can also click <strong>Run AI analysis</strong>.</p>
                )}
              </div>

              <div className="detail-block">
                <h3>Activity</h3>
                {activities.length === 0 ? (
                  <p className="muted-note">No activity yet.</p>
                ) : (
                  <ul className="activity-list">
                    {activities.map((a) => (
                      <li key={a.id} className="activity-item">
                        <span className={`activity-dot ${a.type || ''}`} aria-hidden="true" />
                        <div>
                          <p className="activity-msg">{a.message}</p>
                          <div className="activity-time">{formatDateTime(a.createdAtUtc)}</div>
                        </div>
                      </li>
                    ))}
                  </ul>
                )}
              </div>
            </div>
          )}
        </aside>
      </div>

      <LeadFormModal
        open={modalOpen}
        title={editingLead ? 'Edit lead' : 'New lead'}
        subtitle={editingLead ? 'Update lead details and status.' : 'Add a lead. AI will categorize it (Hot/Warm/Cold) and suggest a next action.'}
        initial={editingLead ? toForm(editingLead) : EMPTY_FORM}
        onClose={() => { if (!saving) setModalOpen(false); }}
        onSubmit={handleSave}
        busy={saving}
      />
    </div>
  );
}



