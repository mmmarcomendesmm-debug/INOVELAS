#!/usr/bin/env python3
"""Verifica a demonstração V3 por HTTP; usa somente contas e negócios fictícios.

Sem --write-demo, apenas lê o catálogo e valida os acessos. Com --write-demo,
cria uma contratação identificada como teste e verifica autorização, agenda,
comprovante privado e confirmação. Nunca chama cobrança ou gateway real.
"""
import argparse
import datetime as dt
import json
from pathlib import Path
import time
import urllib.error
import urllib.request
import uuid
import io
from collections import Counter
from urllib.parse import urlencode
from concurrent.futures import ThreadPoolExecutor


class Client:
    def __init__(self, base):
        self.base = base.rstrip('/')
        self.token = None

    def call(self, path, method='GET', data=None, expected=(200,), raw=False, content_type=None):
        headers = {}
        if self.token:
            headers['Authorization'] = 'Bearer ' + self.token
        if data is not None:
            if isinstance(data, bytes):
                body = data
                headers['Content-Type'] = content_type or 'application/octet-stream'
            else:
                body = json.dumps(data).encode()
                headers['Content-Type'] = 'application/json'
        else:
            body = None
        request = urllib.request.Request(self.base + path, data=body, headers=headers, method=method)
        try:
            with urllib.request.urlopen(request, timeout=45) as response:
                status, value = response.status, response.read()
        except urllib.error.HTTPError as error:
            status, value = error.code, error.read()
        assert status in expected, f'{method} {path}: HTTP {status}: {value[:500]!r}'
        if raw or not value:
            return value
        try:
            return json.loads(value)
        except ValueError:
            return value.decode(errors='replace')

    def login(self, username):
        result = self.call('/api/auth/login', 'POST', {'email': username, 'password': username})
        self.token = result['token']
        return result['user']

    def upload(self, path, name, data, content_type, expected=(200,)):
        boundary = 'inovelas-check-' + uuid.uuid4().hex
        body = (f'--{boundary}\r\nContent-Disposition: form-data; name="file"; filename="{name}"\r\n'
                f'Content-Type: {content_type}\r\n\r\n').encode() + data + f'\r\n--{boundary}--\r\n'.encode()
        return self.call(path, 'POST', body, expected=expected, content_type='multipart/form-data; boundary=' + boundary)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--base-url', default='http://localhost:8080')
    parser.add_argument('--expected-version', default='3.1.0')
    parser.add_argument('--report', default='/tmp/inovelas-demo-v3-verificacao.json')
    parser.add_argument('--write-demo', action='store_true')
    parser.add_argument('--all-logins', action='store_true')
    args = parser.parse_args()
    public = Client(args.base_url)
    health = public.call('/api/health')
    cfg = public.call('/api/config')
    assert health['status'] == 'ok' and health['version'] == args.expected_version, health
    assert cfg.get('demoEnabled'), 'As verificações exigem demonstração habilitada.'
    report = {'url': args.base_url, 'checkedAt': dt.datetime.now(dt.timezone.utc).isoformat(),
              'health': health, 'config': cfg, 'checks': [], 'accounts': [], 'companies': []}

    def checked(label):
        report['checks'].append(label)
        print('OK:', label, flush=True)

    # A demo session isolates the seeded catalog from any real imported businesses.
    catalog = Client(args.base_url)
    catalog.login('usuario1')
    companies = catalog.call('/api/companies?limit=100')['data']
    demo = [x for x in companies if x.get('isDemo')]
    assert len(demo) == 50, f'Esperadas cinquenta prestadoras fictícias, encontradas {len(demo)}'
    assert len({x['id'] for x in demo}) == 50 and len({x['name'] for x in demo}) == 50
    categories = Counter(x['category'] for x in demo)
    assert len(categories) == 10 and set(categories.values()) == {5}, categories
    for category, count in categories.items():
        filtered = catalog.call('/api/companies?' + urlencode({'category':category,'limit':100}))
        assert filtered['total'] == count and len(filtered['data']) == count
        assert all(x['category'] == category for x in filtered['data'])
    assert cfg['demoStats'] == {'providers':50,'professionals':90,'customers':10,'categories':10}, cfg
    checked('50 negócios independentes; 10 categorias com 5 cadastros cada; filtros e contadores corretos')
    staff_count = listing_count = portfolio_count = 0
    for company in demo:
        ident = company['id']
        staff = public.call(f'/api/companies/{ident}/team')
        listings = public.call(f'/api/companies/{ident}/listings')
        portfolio = public.call(f'/api/companies/{ident}/portfolio')
        assert len(staff) in (1,5) and len(listings) == len(staff) and len(portfolio) >= len(staff), company['name']
        assert all(s['gender'] in ['feminino', 'masculino', 'outro', 'nao_informado'] for s in staff)
        assert all(s['imageUrl'].startswith('/demo/people/') and s['title'] and s['biography'] for s in staff)
        assert company.get('operatorName'), company
        assert all(l['price'] > 0 for l in listings)
        staff_count += len(staff); listing_count += len(listings); portfolio_count += len(portfolio)
        report['companies'].append({'profile': company, 'staff': staff, 'listings': listings, 'portfolio': portfolio})
    assert staff_count == 90 and listing_count == 90 and portfolio_count >= 90
    checked('50 responsáveis, 90 profissionais com foto/função/gênero, 90 ofertas e portfólios públicos')
    report['counts'] = {'providers': len(demo), 'professionals': staff_count, 'listings': listing_count, 'portfolio': portfolio_count}

    actors = {}
    for username, role in [('admin','admin'),('prestadora1','entrepreneur'),('prestadora2','entrepreneur'),('prestadora50','entrepreneur'),('usuario1','customer'),('usuario2','customer')]:
        actor = Client(args.base_url)
        account = actor.login(username)
        assert account['role'] == role, (username, account['role'])
        report['accounts'].append({'login': username, 'name': account['name'], 'role': account['role']})
        actors[username] = actor
    checked('Acessos de administrador, prestadoras e usuários com perfis distintos')
    admin, seller, other_seller, buyer, other_buyer = [actors[x] for x in ['admin','prestadora1','prestadora2','usuario1','usuario2']]
    admin.call('/api/admin/summary')
    for import_path in ['/api/admin/companies/import', '/api/admin/companies/import/']:
        admin.call(import_path, 'POST', [], expected=(403,404))
    buyer.call('/api/admin/summary', expected=(403,))
    seller.call('/api/admin/summary', expected=(403,))
    own_companies = seller.call('/api/seller/companies')
    company_id = own_companies[0]['id']
    other_seller.call(f'/api/seller/team?companyId={company_id}', expected=(403,))
    buyer.call(f'/api/seller/team?companyId={company_id}', expected=(403,))
    public.call('/api/auth/me', expected=(401,))
    newest_seller = actors['prestadora50']
    newest_companies = newest_seller.call('/api/seller/companies')
    assert len(newest_companies) == 1 and newest_companies[0]['id'] != company_id
    newest_seller.call(f'/api/seller/team?companyId={company_id}', expected=(403,))
    seller.call(f"/api/seller/team?companyId={newest_companies[0]['id']}", expected=(403,))
    checked('Permissões: gestão exclusiva da própria equipe, incluindo prestadora50, e administração protegida')

    if args.write_demo:
        listing = next(x for x in public.call(f'/api/companies/{company_id}/listings') if x['kind'] == 'service')
        # Select an unused future half-hour so reruns do not fail on a previous
        # test appointment. Existing demonstration records remain untouched.
        existing = seller.call(f'/api/appointments?companyId={company_id}')
        used = {dt.datetime.fromisoformat(x['scheduledAt'].replace('Z', '+00:00')).replace(tzinfo=dt.timezone.utc)
                for x in existing if x['status'] in ['confirmed', 'in_progress']}
        scheduled = (dt.datetime.now(dt.timezone.utc) + dt.timedelta(days=21)).replace(hour=16, minute=0, second=0, microsecond=0)
        while scheduled in used:
            scheduled += dt.timedelta(minutes=30)
        checkout = {'listingId': listing['id'], 'quantity': 1, 'paymentMethod': 'demo',
                    'demoPaymentMethod':'pix', 'scheduledAt': scheduled.isoformat(), 'notes': 'Verificação funcional V3 - contratação fictícia, sem transferência financeira.'}
        booking = buyer.call('/api/checkout', 'POST', checkout)
        order_id = booking['orderId']; appointment_id = booking['appointmentId']
        assert booking['total'] == listing['price'], booking
        report['testOrderId'] = order_id; report['testAppointmentId'] = appointment_id
        order = buyer.call(f'/api/orders/{order_id}')
        assert order['paymentMethod'] == 'demo' and order['demoPaymentMethod'] == 'pix'
        assert not order.get('externalPaymentId') and not order.get('paidAt')
        code_path = f'/api/orders/{order_id}/demo-payment-code'
        payment_code = buyer.call(code_path)
        expected_code = f"INOVELAS-DEMO|PEDIDO={order_id}|VALOR={booking['total']:.2f}|MOEDA=BRL|SEM-VALOR-FINANCEIRO"
        assert payment_code['code'] == expected_code and payment_code['isDemo']
        assert buyer.call(code_path)['code'] == expected_code
        assert seller.call(code_path)['code'] == expected_code
        public.call(code_path, expected=(401,))
        other_buyer.call(code_path, expected=(403,404))
        other_seller.call(code_path, expected=(403,404))
        buyer.call(f'/api/orders/{order_id}/pix', 'POST', {}, expected=(400,))
        buyer.call('/api/checkout', 'POST', {**checkout,'demoPaymentMethod':'invalid'}, expected=(400,))
        # Old clients without the new optional field still create a Pix demonstration.
        legacy_input = {k:v for k,v in checkout.items() if k != 'demoPaymentMethod'}
        legacy_order = buyer.call('/api/checkout', 'POST', legacy_input)
        assert buyer.call(f"/api/orders/{legacy_order['orderId']}")['demoPaymentMethod'] == 'pix'
        for choice in ['card_on_delivery','cash','arrange']:
            candidate = buyer.call('/api/checkout', 'POST', {**checkout,'demoPaymentMethod':choice})
            persisted = buyer.call(f"/api/orders/{candidate['orderId']}")
            assert persisted['paymentMethod'] == 'demo' and persisted['demoPaymentMethod'] == choice
            assert not persisted.get('externalPaymentId') and not persisted.get('paidAt')
            buyer.call(f"/api/orders/{candidate['orderId']}/demo-payment-code", expected=(400,))
        report['demoPaymentCode'] = payment_code
        checked('Quatro formas demonstrativas persistidas; código Pix de teste estável e privado; cobrança real bloqueada')
        buyer.call('/api/appointments', 'POST', {'companyId':company_id, 'listingId':listing['id'],
                   'scheduledAt':scheduled.isoformat()}, expected=(400,))
        seller.call('/api/seller/listings', 'POST', {'companyId':company_id, 'name':'Oferta inválida de teste',
                    'kind':'service', 'price':10, 'imageUrl':'javascript:alert(1)'}, expected=(400,))
        seller.call(f'/api/seller/orders/{order_id}/offline-payment', 'PUT', {}, expected=(400,))
        buyer.call(f'/api/seller/orders/{order_id}/offline-payment', 'PUT', {}, expected=(403,))
        buyer.call(f'/api/orders/{order_id}/simulate-payment', 'POST', {})
        order = buyer.call(f'/api/orders/{order_id}')
        assert order['isDemo'] and not order.get('paidAt') and order['paymentEvidenceStatus'] == 'submitted'
        receipt_path = f'/api/orders/{order_id}/receipt'
        assert buyer.call(receipt_path, raw=True)
        assert seller.call(receipt_path, raw=True)
        public.call(receipt_path, expected=(401,))
        other_buyer.call(receipt_path, expected=(403,404))
        other_seller.call(receipt_path, expected=(403,404))
        other_seller.call(f'/api/seller/orders/{order_id}/offline-payment', 'PUT', {}, expected=(403,))
        buyer.upload(f'/api/orders/{order_id}/receipt', 'malicioso.svg', b'<svg onload="alert(1)"></svg>', 'image/svg+xml', expected=(400,415))
        # Documento de teste legível, sem reproduzir comprovantes bancários reais.
        from reportlab.pdfgen.canvas import Canvas
        receipt_buffer = io.BytesIO()
        canvas = Canvas(receipt_buffer)
        canvas.setFont('Helvetica-Bold', 15)
        canvas.drawString(48, 780, 'INOV ELAS - COMPROVANTE FICTICIO DE TESTE')
        canvas.setFont('Helvetica', 12)
        for line_number, text in enumerate(['SEM TRANSFERENCIA DE DINHEIRO OU VALOR FISCAL',
                'Pedido: ' + order_id, 'Valor demonstrativo: R$ %.2f' % booking['total'],
                'Arquivo usado somente para verificar o envio e a conferencia.']):
            canvas.drawString(48, 742 - line_number * 26, text)
        canvas.save()
        buyer.upload(f'/api/orders/{order_id}/receipt', 'comprovante-teste-ficticio.pdf', receipt_buffer.getvalue(), 'application/pdf')
        order = buyer.call(f'/api/orders/{order_id}')
        assert not order.get('paidAt') and order['paymentEvidenceStatus'] == 'submitted'
        checked('Contratação e comprovante privado; envio não confirma pagamento; acessos indevidos bloqueados')
        seller.call(f'/api/seller/orders/{order_id}/offline-payment', 'PUT', {})
        order = buyer.call(f'/api/orders/{order_id}')
        assert order.get('paidAt') and order['paymentEvidenceStatus'] == 'confirmed'
        buyer.call(f'/api/orders/{order_id}/simulate-payment', 'POST', {}, expected=(400,))
        buyer.call(f'/api/appointments/{appointment_id}/cancel', 'PUT', {}, expected=(400,))
        seller.call(f'/api/seller/appointments/{appointment_id}/status', 'PUT', {'status':'confirmed'})
        other_buyer.call('/api/checkout', 'POST', checkout, expected=(409,))
        checked('Confirmação pela responsável e bloqueio de horário já confirmado')
        seller.call(f'/api/seller/appointments/{appointment_id}/status', 'PUT', {'status':'in_progress'})
        seller.call(f'/api/seller/appointments/{appointment_id}/status', 'PUT', {'status':'completed'})
        seller.call(f'/api/seller/orders/{order_id}/status', 'PUT', {'status':'fulfilled'})
        checked('Atendimento e pedido concluídos após recebimento confirmado')

        # Two requests may target the same time, but only one may be accepted.
        race_scheduled = scheduled + dt.timedelta(days=1)
        while race_scheduled in used:
            race_scheduled += dt.timedelta(minutes=30)
        race_checkout = {**checkout, 'scheduledAt':race_scheduled.isoformat(),
                         'notes':'Verificação concorrente V3 - solicitações fictícias'}
        first = buyer.call('/api/checkout', 'POST', race_checkout)
        second = other_buyer.call('/api/checkout', 'POST', race_checkout)
        def confirm(candidate):
            # Separate client per request, reusing the already authenticated token.
            concurrent = Client(args.base_url); concurrent.token = seller.token
            result = concurrent.call(f"/api/seller/appointments/{candidate['appointmentId']}/status",
                                     'PUT', {'status':'confirmed'}, expected=(200,409))
            return candidate, 'error' not in result
        with ThreadPoolExecutor(max_workers=2) as pool:
            attempts = list(pool.map(confirm, [first,second]))
        assert sum(accepted for _,accepted in attempts) == 1, attempts
        for candidate, accepted in attempts:
            if accepted:
                seller.call(f"/api/seller/appointments/{candidate['appointmentId']}/status", 'PUT', {'status':'in_progress'})
                seller.call(f"/api/seller/appointments/{candidate['appointmentId']}/status", 'PUT', {'status':'completed'}, expected=(400,))
                owner = buyer if candidate['orderId'] == first['orderId'] else other_buyer
                owner.call(f"/api/orders/{candidate['orderId']}/simulate-payment", 'POST', {})
                seller.call(f"/api/seller/orders/{candidate['orderId']}/offline-payment", 'PUT', {})
                seller.call(f"/api/seller/appointments/{candidate['appointmentId']}/status", 'PUT', {'status':'completed'})
                seller.call(f"/api/seller/orders/{candidate['orderId']}/status", 'PUT', {'status':'fulfilled'})
            else:
                seller.call(f"/api/seller/appointments/{candidate['appointmentId']}/status", 'PUT', {'status':'rejected'})
                owner = buyer if candidate['orderId'] == first['orderId'] else other_buyer
                owner.call(f"/api/orders/{candidate['orderId']}/simulate-payment", 'POST', {}, expected=(400,))
                seller.call(f"/api/seller/appointments/{candidate['appointmentId']}/status", 'PUT', {'status':'confirmed'}, expected=(400,))
        checked('Concorrência de agenda: só um aceite, conclusão sem pagamento e reativação após recusa bloqueadas')
        conversation = buyer.call('/api/conversations', 'POST', {'companyId':company_id})
        conv_id = conversation.get('id') or conversation.get('conversationId')
        buyer.call(f'/api/conversations/{conv_id}/messages', 'POST', {'body':'Mensagem fictícia de verificação: contratação demonstrativa concluída.'})
        messages = seller.call(f'/api/conversations/{conv_id}/messages')
        assert any('Mensagem fictícia de verificação' in x['body'] for x in messages)
        other_buyer.call(f'/api/conversations/{conv_id}/messages', expected=(403,404))
        checked('Mensagens entre cliente e responsável, com acesso restrito')

    if args.all_logins:
        authenticated = {x['login'] for x in report['accounts']}
        for prefix, role, count in [('prestadora','entrepreneur',50),('usuario','customer',10)]:
            for number in range(1,count + 1):
                username = prefix + str(number)
                if username in authenticated:
                    continue
                actor = Client(args.base_url)
                account = actor.login(username)
                assert account['role'] == role
                report['accounts'].append({'login':username,'name':account['name'],'role':role})
                time.sleep(.1)
        assert len(report['accounts']) == 61
        checked('Todos os 61 logins e senhas demonstrativos foram autenticados')
    target = Path(args.report); target.parent.mkdir(parents=True, exist_ok=True)
    target.write_text(json.dumps(report, ensure_ascii=False, indent=2))
    print('Relatório de verificação:', target, flush=True)


if __name__ == '__main__':
    main()
