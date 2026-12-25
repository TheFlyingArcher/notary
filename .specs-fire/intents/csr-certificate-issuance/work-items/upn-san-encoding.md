---
id: upn-san-encoding
title: Encode UPN alternative names correctly
intent: csr-certificate-issuance
complexity: medium
mode: confirm
status: completed
depends_on: []
created: 2026-12-22T00:00:00Z
run_id: run-physical-device-auth-pki-a8eb60-001
completed_at: 2026-12-23T00:52:33.823Z
---

# Work Item: Encode UPN alternative names correctly

## Description

Write a User Principal alternative name as an otherName with the Microsoft UPN OID instead of a directoryName, so Windows smart card logon can map the certificate to an account.

## Acceptance Criteria

- [ ] A UserPrincipal name is encoded as otherName 1.3.6.1.4.1.311.20.2.3 with an explicitly tagged UTF8String
- [ ] A blank or malformed UPN (not user@suffix) is rejected with an Invalid Result before a key is generated
- [ ] A test first shows the current failure, then parses the issued certificate and checks the OID, tagging and value
- [ ] DNS, e-mail, IP address and URI names are encoded exactly as before

## Technical Notes

`CertificateService.AddSubjectAlternativeNames`. `GeneralName` with a string cannot build an otherName: use `new GeneralName(GeneralName.OtherName, new DerSequence(oid, new DerTaggedObject(true, 0, new DerUtf8String(upn))))`. Put the OID in a shared constant because csr-parsing reads it. No other SAN kinds change.

## Dependencies

(none)
