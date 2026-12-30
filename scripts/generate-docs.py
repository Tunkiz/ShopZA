#!/usr/bin/env python3
"""Regenerate the database data dictionary, ERDs and API catalogue from the specification.

Usage (from the repository root):  python3 scripts/generate-docs.py [path-to-specification.md]

Reads  documentation/requirements/ShopZA-Specification-v1.2.md  (sections 6 and 7)
Writes documentation/database/data-dictionary.md
       documentation/database/erd.md
       documentation/api/api-catalogue.md
The specification is the source; do not edit the generated files by hand.
"""
import re, sys, pathlib
ROOT = pathlib.Path(__file__).resolve().parent.parent
SPEC = pathlib.Path(sys.argv[1]) if len(sys.argv) > 1 else ROOT / 'documentation/requirements/ShopZA-Specification-v1.2.md'
R = str(ROOT / 'documentation') + '/'
src = SPEC.read_text(encoding='utf-8').split('\n')
def idx(prefix):
    for i, l in enumerate(src):
        if l.startswith(prefix): return i
    raise SystemExit('section not found: ' + prefix)
s6 = idx('# 6. Database Design'); s7 = idx('# 7. API Design'); s8 = idx('# 8. Frontend')
tables = []; cur = None; sec = None
for l in src[s6:s7]:
    m = re.match(r'## (6\.\d) (.*)', l)
    if m: sec = (m.group(1), m.group(2)); cur = None; continue
    m = re.match(r'### (.*)', l)
    if m: cur = {'name': m.group(1).strip(), 'sec': sec, 'fields': [], 'notes': []}; tables.append(cur); continue
    if cur is None: continue
    if l.startswith('- '): cur['fields'].append(l[2:].strip())
    elif l.strip() and not l.startswith('---') and not l.startswith('#'): cur['notes'].append(l.strip())
MOD={'Users':'Identity','Roles':'Identity','UserRoles':'Identity','CustomerAddresses':'Customers',
'Vendors':'Vendors','VendorUsers':'Vendors','VendorDocuments':'Vendors','Stores':'Stores','StoreServiceAreas':'Stores',
'Categories':'Catalogue','Products':'Catalogue','ProductGroups':'Catalogue','ProductImages':'Catalogue','ProductVariants':'Catalogue',
'InventoryItems':'Inventory','StockReservations':'Inventory','StockMovements':'Inventory',
'Carts':'Shopping','CartItems':'Shopping','CheckoutSessions':'Shopping',
'Orders':'Orders','VendorOrders':'Orders','OrderItems':'Orders','OrderStatusHistory':'Orders',
'AdminInvitations':'Identity','AdminMfaRecoveryCodes':'Identity',
'Payments':'Payments','PaymentTransactions':'Payments','PaymentAllocations':'Payments','Refunds':'Payments','WebhookEvents':'Payments',
'DeliveryProviders':'Deliveries','DeliveryQuotes':'Deliveries','Deliveries':'Deliveries','DeliveryEvents':'Deliveries',
'OutboxMessages':'Platform'}
SCHEMA={m:m.lower() for m in set(MOD.values())}
REF={'CustomerId':'Users','UserId':'Users','RoleId':'Roles','VendorId':'Vendors','StoreId':'Stores','ProductId':'Products',
'ProductGroupId':'ProductGroups','CategoryId':'Categories','ParentCategoryId':'Categories','VariantId':'ProductVariants',
'InventoryItemId':'InventoryItems','CheckoutSessionId':'CheckoutSessions','OrderId':'Orders','VendorOrderId':'VendorOrders',
'OrderItemId':'OrderItems','PaymentId':'Payments','DeliveryId':'Deliveries','DeliveryProviderId':'DeliveryProviders','CartId':'Carts','InvitedBy':'Users','TargetUserId':'Users','EnrollingUserId':'Users','ReviewedBy':'Users','CreatedBy':'Users'}
assert all(t['name'] in MOD for t in tables), [t['name'] for t in tables if t['name'] not in MOD]
def colname(f): return re.split(r'[ ,(]',f,maxsplit=1)[0]
def colnote(f):
    n=f[len(colname(f)):].strip(' ,')
    return n
rels=[]
for t in tables:
    t['module']=MOD[t['name']]; t['cols']=[]
    # merge "nullable" fragments already in bullets
    for f in t['fields']:
        c=colname(f); n=colnote(f)
        if c in ('PasswordHash',): c='PasswordHash'; n='or external identity reference'
        ref=None
        if c in REF and not (c=='Id'):
            ref=REF[c]
            if c=='CustomerId' and t['name']=='Orders': ref='Users'
            rels.append((t['name'],c,ref))
        t['cols'].append((c,n,ref))
# data dictionary
out=['---','title: Data dictionary','status: generated','---','',
'# ShopZA data dictionary','',
'> Generated from [ShopZA-Specification-v1.2.md](../requirements/ShopZA-Specification-v1.2.md) section 6 by `scripts/generate-docs.py`. **Do not edit by hand**: change the specification (or the generator) and regenerate. Column types and constraints are decided during implementation by the EF Core configuration; this page lists the columns and rules the specification requires.','',
'Conventions that apply to every table (specification section 6 and [ADR-0011](../decisions/0011-money-vat-and-identifiers.md)): UUIDv7 primary keys, `numeric(12,2)` money with an explicit currency, `timestamptz` in UTC, one PostgreSQL schema per module.','',
'| Module | Schema | Tables |','|---|---|---|']
mods={}
for t in tables: mods.setdefault(t['module'],[]).append(t['name'])
for m,ts in mods.items(): out.append(f"| {m} | `{SCHEMA[m]}` | {', '.join(ts)} |")
out+=['','Planned but not yet specified in detail (section 6.8): Notifications, DeviceTokens, ProductReviews, StoreReviews, Promotions, Discounts, AuditLogs, VendorPayouts, LedgerEntries, CommissionRules. They are added to the specification when their phase starts. Changes decided after specification v1.2 are listed in [schema additions](schema-additions-since-spec-v1.2.md).','',
'Note: the specification has no separate `Customers` table. Every `CustomerId` column refers to `Identity.Users.Id` for a user holding the Customer role.','']
cur=None
for t in tables:
    out+=[f"## {t['name']}",'',f"Module: **{t['module']}** · Schema: `{SCHEMA[t['module']]}` · Specification: section {t['sec'][0]}",'']
    for n in t['notes']:
        out.append(n if n.startswith('>') else n); out.append('')
    out+=['| Column | Notes | References |','|---|---|---|']
    for c,n,ref in t['cols']:
        r=''
        if ref:
            cross = MOD[ref]!=t['module']
            r=f"`{MOD[ref].lower()}.{ref}`"+(' (cross-module: id only, no database foreign key)' if cross else '')
        note = n.replace('|', '\\|')
        out.append(f"| `{c}` | {note} | {r} |")
    out.append('')
open(R+'database/data-dictionary.md','w',encoding='utf-8').write('\n'.join(out))
cross=[(a,b,c) for a,b,c in rels if MOD[a]!=MOD[c]]
print(len(tables),'tables;',len(rels),'references;',len(cross),'cross-module')
# ---------- ERD (mermaid) per module group ----------
def erd(names, title):
    lines=['```mermaid','erDiagram']
    for t in tables:
        if t['name'] in names:
            lines.append(f"  {t['name']} {{")
            for c,n,ref in t['cols'][:0]: pass
            if t['name']!='UserRoles': lines.append('    uuid Id PK')

            for c,n,ref in t['cols']:
                if ref and c!='Id': lines.append(f"    uuid {c} {'PK,FK' if t['name']=='UserRoles' else 'FK'}")
            lines.append('  }')
    seen=set()
    for a,c,b in rels:
        if a in names and b in names and (a,b,c) not in seen:
            seen.add((a,b,c)); lines.append(f"  {b} ||--o{{ {a} : \"{c}\"")
    lines.append('```'); return '\n'.join(lines)
groups=[('Identity and customers',['Users','Roles','UserRoles','AdminInvitations','AdminMfaRecoveryCodes','CustomerAddresses']),
('Vendors and stores',['Users','Vendors','VendorUsers','VendorDocuments','Stores','StoreServiceAreas']),
('Catalogue and inventory',['Stores','Categories','Products','ProductGroups','ProductImages','ProductVariants','InventoryItems','StockReservations','StockMovements']),
('Shopping and checkout',['Users','Products','Stores','Carts','CartItems','CheckoutSessions','StockReservations','DeliveryQuotes']),
('Orders, payments and refunds',['Users','Orders','VendorOrders','OrderItems','OrderStatusHistory','Payments','PaymentTransactions','PaymentAllocations','Refunds']),
('Deliveries',['VendorOrders','DeliveryProviders','DeliveryQuotes','Deliveries','DeliveryEvents'])]
open(R+'database/erd.md','w',encoding='utf-8').write('---\ntitle: Entity relationship diagrams\nstatus: generated\n---\n\n# Entity relationship diagrams\n\n> Generated from the specification by `scripts/generate-docs.py`. Do not edit by hand. Primary and foreign keys only; all columns are in the [data dictionary](data-dictionary.md). Tables from other modules appear where a relationship crosses a module boundary; those relationships are logical (id only, no database foreign key). See [database design](database-design.md).\n\n' + '\n\n'.join(f"## {t}\n\n{erd(set(n),t)}" for t,n in groups) + '\n')
# ---------- API ----------
sec=None;eps=[];sections={}
for l in src[s7:s8]:
    m=re.match(r'## (7\.\d+) (.*)',l)
    if m: sec=m.group(1),m.group(2); continue
    m=re.match(r'(GET|POST|PUT|DELETE|PATCH)\s+(/\S+)\s*(.*)',l)
    if m and sec: eps.append((sec,m.group(1),m.group(2),m.group(3).strip()))
print(len(eps),'endpoints')
def auth(path,sec,method):
    p=path.replace('/api/v1','')
    if p in ('/auth/change-password', '/auth/logout-everywhere', '/auth/sessions', '/auth/sessions/{id}/revoke'): return 'Customer'
    pub=('/auth/register','/auth/login','/auth/forgot-password','/auth/reset-password','/auth/verify-email','/auth/resend-verification','/auth/refresh')
    if p.startswith(pub): return 'Public'
    if p.startswith('/auth/'): return 'Any signed-in user'
    if p.startswith(('/categories','/products','/stores','/discovery')): return 'Public'
    if p.startswith('/payments/webhooks') or p.startswith('/deliveries/webhooks'): return 'Provider signature'
    if p=='/vendors/register': return 'Signed-in user'
    if p.startswith('/admin/auth/invitation/'): return 'Public (single-use invitation token)'
    if p == '/admin/users/invitations' or re.fullmatch(r'/admin/users/\{id\}/mfa-recovery', p): return 'SuperAdministrator'
    if p in ('/vendors/auth/antiforgery', '/vendors/auth/login', '/vendors/auth/mfa/verify', '/vendors/auth/forgot-password', '/vendors/auth/reset-password'): return 'Public'
    if p == '/vendors/registration' or p.startswith('/vendors/registration/'): return 'Public'
    if p.startswith('/vendors/auth/'): return 'Vendor, VendorStaff'
    if p == '/vendors/me' and method == 'GET': return 'VendorApplicant, Vendor, VendorStaff (vendor-scoped)'
    if p == '/vendors/me/stores' and method == 'GET': return 'VendorApplicant, Vendor, VendorStaff (vendor-scoped)'
    if p == '/vendors/me/agreement' or p == '/vendors/me/submit' or p.startswith('/vendors/me/documents'):
        if p.startswith('/vendors/me/documents') and method == 'GET':
            return 'VendorApplicant, Vendor (owner only)'
        return 'VendorApplicant (own application)'
    if p == '/vendors/me' and method == 'PUT': return 'VendorApplicant (own application)'
    if p.startswith('/vendors/me'): return 'Vendor, VendorStaff (vendor-scoped)'
    if re.fullmatch(r'/admin/users/\{id\}/(disable|enable|role)', p): return 'SuperAdministrator'
    if p.startswith('/admin'): return 'Administrator, SuperAdministrator'
    if p.startswith(('/customers','/cart','/checkout','/orders','/payments','/notifications')): return 'Customer (own data only)'
    return '?'
def module(path):
    p=path.replace('/api/v1','')
    for k,v in [('/auth','Identity'),('/customers','Customers'),('/vendors','Vendors'),('/categories','Catalogue'),('/products','Catalogue'),('/stores','Stores'),('/discovery','Discovery'),('/cart','Shopping'),('/checkout','Shopping'),('/orders','Orders'),('/payments','Payments'),('/deliveries','Deliveries'),('/notifications','Notifications'),('/admin','Administration')]:
        if p.startswith(k): return v
    return '?'
IDEM=('/checkout/confirm','/payments/initiate','/refunds')
o=['---','title: API catalogue','status: generated','---','','# ShopZA API catalogue','',
'> Generated from [ShopZA-Specification-v1.2.md](../requirements/ShopZA-Specification-v1.2.md) section 7 by `scripts/generate-docs.py`. **Do not edit by hand.** Once the API exists, the OpenAPI document produced by the API project becomes the source of truth for request and response shapes; this catalogue stays as the planning view of who may call what.','',
'Base path `/api/v1`. Errors use RFC 9457 `application/problem+json`. Endpoints marked **Idempotency-Key** require that header. The "Access" column is the planned authorization rule: it is enforced on the backend, never only in the frontend (specification section 10.1). Vendor endpoints are resource-scoped: a vendor user can only reach their own vendor, stores, products and orders.','',
f'Total endpoints: **{len(eps)}**.','','Endpoints decided after specification v1.2 (customer reviews, proposed) are listed in the [Reviews module design](../architecture/08-reviews-module.md), section 5.','']
cur=None
for (sn,st),meth,path,cm in eps:
    if cur!=sn:
        o+=['',f'## {sn} {st}','','| Method | Path | Module | Access | Notes |','|---|---|---|---|---|']; cur=sn
    note=cm.strip('()')
    if any(path.endswith(i) or i in path and path.endswith(i) for i in IDEM) or path.endswith('/refunds'): note=('**Idempotency-Key**. '+note).strip()
    o.append(f"| {meth} | `{path}` | {module(path)} | {auth(path,sn,meth)} | {note} |")
open(R+'api/api-catalogue.md','w',encoding='utf-8').write('\n'.join(o)+'\n')
bad=[e for e in eps if auth(e[2],e[0][0],e[1])=='?' or module(e[2])=='?']
print('unmapped',bad)
