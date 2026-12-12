namespace FleetManagement.Api;

/// <summary>
/// The worked examples the OpenAPI document carries.
/// </summary>
/// <remarks>
/// <para>
/// An example generated from the schema is a **schema echo**: it shows the shape of a value
/// without showing what a value looks like. The whole point of an example is that a consumer
/// can see a real-looking answer — a real plate number, a real Bangla subject, a real error
/// body with a named field — and recognise it without reading the code.
/// </para>
/// <para>
/// The examples live in **one file** rather than one beside each endpoint, because they are
/// read as a set: they are the document's worked examples, and they belong together the way
/// the document belongs together. A file per endpoint would scatter them across eleven
/// directories and make the set impossible to read at once.
/// </para>
/// <para>
/// The examples are keyed by **operation id**, which is the one name Swashbuckle gives an
/// operation that is stable across a reordering of the routes.
/// </para>
/// </remarks>
public static class OpenApiExamples
{
    /// <summary>
    /// The example for an operation's success response, or null when the operation has none.
    /// </summary>
    /// <param name="operationId">The operation's id.</param>
    public static string? SuccessFor(string operationId) => Examples.GetValueOrDefault(operationId);

    /// <summary>
    /// The example for an operation's error response — always the error contract, because
    /// every failure in the API is shaped the same way.
    /// </summary>
    public static string ErrorExample() => """
        {
          "errors": [
            {
              "field": "name",
              "code": "required",
              "message": "The rule name is required."
            }
          ]
        }
        """;

    /// <summary>The worked examples, keyed by operation id.</summary>
    private static readonly Dictionary<string, string> Examples = new()
    {
        ["Health"] = """
            {
              "status": "ok"
            }
            """,

        ["SignIn"] = """
            {
              "token": "<the JWT returned by this endpoint>",
              "tokenType": "Bearer",
              "expiresAtUtc": "2026-12-12T09:30:00Z",
              "expiresAt": "2026-12-12T15:30:00Z",
              "userId": "a3f1c2d4-5e6f-4a7b-8c9d-0e1f2a3b4c5d",
              "clientCompanyId": 1,
              "role": "HrOfficer"
            }
            """,

        ["GetCurrentCompany"] = """
            {
              "id": 1,
              "name": "Acme Logistics",
              "nameBn": "অ্যাকমি লজিস্টিকস"
            }
            """,

        ["ListUsers"] = """
            {
              "items": [
                {
                  "id": "a3f1c2d4-5e6f-4a7b-8c9d-0e1f2a3b4c5d",
                  "userName": "acme.hr",
                  "role": "HrOfficer",
                  "clientCompanyId": 1,
                  "language": "en",
                  "isActive": true
                },
                {
                  "id": "b7e4d1a9-2c3d-4e5f-9a8b-7c6d5e4f3a2b",
                  "userName": "acme.driver1",
                  "role": "Driver",
                  "clientCompanyId": 1,
                  "language": "bn",
                  "isActive": true
                }
              ],
              "page": 1,
              "pageSize": 20,
              "totalCount": 4,
              "totalPages": 1
            }
            """,

        ["GetUserById"] = """
            {
              "id": "a3f1c2d4-5e6f-4a7b-8c9d-0e1f2a3b4c5d",
              "userName": "acme.hr",
              "role": "HrOfficer",
              "clientCompanyId": 1,
              "language": "en",
              "isActive": true
            }
            """,

        ["ListTruckDocuments"] = """
            {
              "items": [
                {
                  "id": 1,
                  "documentType": "Licence",
                  "number": "DL-2026-0001",
                  "expiryDate": "2027-03-31",
                  "isExpired": false,
                  "isNonExpiring": false,
                  "issuedBy": "Dhaka Metropolitan Police"
                },
                {
                  "id": 2,
                  "documentType": "Registration",
                  "number": "REG-2026-0044",
                  "expiryDate": "2026-11-30",
                  "isExpired": true,
                  "isNonExpiring": false,
                  "issuedBy": "Bangladesh Road Transport Authority"
                }
              ],
              "page": 1,
              "pageSize": 20,
              "totalCount": 3,
              "totalPages": 1,
              "truckId": 12,
              "plateNumber": "Dhaka-Metro-ga-11-7788",
              "todayInDhaka": "2026-12-12",
              "expiredDocuments": [
                {
                  "documentType": "Registration",
                  "number": "REG-2026-0044",
                  "expiryDate": "2026-11-30"
                }
              ]
            }
            """,

        ["RecordTruckDocument"] = """
            {
              "id": 3,
              "documentType": "Insurance",
              "number": "INS-2026-0120",
              "expiryDate": "2027-06-30",
              "isExpired": false,
              "isNonExpiring": false,
              "issuedBy": "Sadris Insurance Company Limited"
            }
            """,

        ["ListDrivers"] = """
            {
              "items": [
                {
                  "id": 41,
                  "name": "Rahim Uddin",
                  "nameBn": "রহিম উদ্দিন",
                  "phone": "+8801711000001",
                  "preferredLanguage": "Bn",
                  "truckId": 12,
                  "isActive": true
                },
                {
                  "id": 42,
                  "name": "Karim Mia",
                  "nameBn": "করিম মিয়া",
                  "phone": "+8801711000002",
                  "preferredLanguage": "En",
                  "truckId": 13,
                  "isActive": true
                }
              ],
              "page": 1,
              "pageSize": 20,
              "totalCount": 110,
              "totalPages": 6
            }
            """,

        ["GetTrip"] = """
            {
              "id": 902,
              "truckId": 12,
              "driverId": 41,
              "origin": "Dhaka Depot",
              "destination": "Chattogram Port",
              "status": "Assigned",
              "idempotencyKey": "phone-2026-12-12-8f2c1a",
              "createdAtUtc": "2026-12-12T06:15:00Z",
              "startedAtUtc": null
            }
            """,

        ["CreateMobileTrip"] = """
            {
              "id": 902,
              "truckId": 12,
              "driverId": 41,
              "origin": "Dhaka Depot",
              "destination": "Chattogram Port",
              "status": "Assigned",
              "idempotencyKey": "phone-2026-12-12-8f2c1a",
              "createdAtUtc": "2026-12-12T06:15:00Z",
              "startedAtUtc": null
            }
            """,

        ["StartMobileTrip"] = """
            {
              "id": 902,
              "truckId": 12,
              "driverId": 41,
              "origin": "Dhaka Depot",
              "destination": "Chattogram Port",
              "status": "InProgress",
              "idempotencyKey": "phone-2026-12-12-8f2c1a",
              "createdAtUtc": "2026-12-12T06:15:00Z",
              "startedAtUtc": "2026-12-12T08:40:00Z"
            }
            """,

        ["ListLetterTemplates"] = """
            {
              "items": [
                {
                  "id": 7,
                  "name": "Licence expiry warning",
                  "subjectEn": "Your driving licence expires on {{expiryDate}}",
                  "subjectBn": "আপনার ড্রাইভিং লাইসেন্স {{expiryDate}} তারিখে মেয়াদ শেষ হবে",
                  "bodyEn": "Dear {{name}}, your driving licence expires on {{expiryDate}}. Please renew it at the Dhaka Metropolitan Police office before the date.",
                  "bodyBn": "প্রিয় {{name}}, আপনার ড্রাইভিং লাইসেন্স {{expiryDate}} তারিখে মেয়াদ শেষ হবে। দয়া করে তারিখের আগে ঢাকা মেট্রোপলিটন পুলিশ অফিসে নবায়ন করুন।",
                  "createdAtUtc": "2026-12-01T04:00:00Z",
                  "updatedAtUtc": null
                }
              ],
              "page": 1,
              "pageSize": 20,
              "totalCount": 1,
              "totalPages": 1
            }
            """,

        ["GetLetterTemplate"] = """
            {
              "id": 7,
              "name": "Licence expiry warning",
              "subjectEn": "Your driving licence expires on {{expiryDate}}",
              "subjectBn": "আপনার ড্রাইভিং লাইসেন্স {{expiryDate}} তারিখে মেয়াদ শেষ হবে",
              "bodyEn": "Dear {{name}}, your driving licence expires on {{expiryDate}}. Please renew it at the Dhaka Metropolitan Police office before the date.",
              "bodyBn": "প্রিয় {{name}}, আপনার ড্রাইভিং লাইসেন্স {{expiryDate}} তারিখে মেয়াদ শেষ হবে। দয়া করে তারিখের আগে ঢাকা মেট্রোপলিটন পুলিশ অফিসে নবায়ন করুন।",
              "createdAtUtc": "2026-12-01T04:00:00Z",
              "updatedAtUtc": null
            }
            """,

        ["CreateLetterTemplate"] = """
            {
              "id": 8,
              "name": "Insurance expiry warning",
              "subjectEn": "Your truck's insurance expires on {{expiryDate}}",
              "subjectBn": "আপনার ট্রাকের বীমা {{expiryDate}} তারিখে মেয়াদ শেষ হবে",
              "bodyEn": "Dear {{name}}, the insurance for truck {{plateNumber}} expires on {{expiryDate}}. Please renew it with your insurer before the date.",
              "bodyBn": "প্রিয় {{name}}, {{plateNumber}} ট্রাকের বীমা {{expiryDate}} তারিখে মেয়াদ শেষ হবে। দয়া করে তারিখের আগে আপনার বীমা কোম্পানির কাছে নবায়ন করুন।",
              "createdAtUtc": "2026-12-12T07:05:00Z",
              "updatedAtUtc": null
            }
            """,

        ["UpdateLetterTemplate"] = """
            {
              "id": 8,
              "name": "Insurance expiry warning",
              "subjectEn": "Your truck's insurance expires on {{expiryDate}}",
              "subjectBn": "আপনার ট্রাকের বীমা {{expiryDate}} তারিখে মেয়াদ শেষ হবে",
              "bodyEn": "Dear {{name}}, the insurance for truck {{plateNumber}} expires on {{expiryDate}}. Please renew it with your insurer before the date.",
              "bodyBn": "প্রিয় {{name}}, {{plateNumber}} ট্রাকের বীমা {{expiryDate}} তারিখে মেয়াদ শেষ হবে। দয়া করে তারিখের আগে আপনার বীমা কোম্পানির কাছে নবায়ন করুন।",
              "createdAtUtc": "2026-12-12T07:05:00Z",
              "updatedAtUtc": "2026-12-12T07:20:00Z"
            }
            """,

        ["ListLetterRules"] = """
            {
              "items": [
                {
                  "id": 3,
                  "name": "Licence expiry warning",
                  "triggerType": "LicenceExpiring",
                  "thresholdDays": 30,
                  "severity": "Warning",
                  "coolDownDays": 30,
                  "condition": {},
                  "templateId": 7,
                  "templateName": "Licence expiry warning",
                  "status": "active",
                  "createdAtUtc": "2026-12-02T05:10:00Z",
                  "activatedAtUtc": "2026-12-02T05:30:00Z",
                  "retiredAtUtc": null
                }
              ],
              "page": 1,
              "pageSize": 20,
              "totalCount": 2,
              "totalPages": 1
            }
            """,

        ["GetLetterRule"] = """
            {
              "id": 3,
              "name": "Licence expiry warning",
              "triggerType": "LicenceExpiring",
              "thresholdDays": 30,
              "severity": "Warning",
              "coolDownDays": 30,
              "condition": {},
              "templateId": 7,
              "templateName": "Licence expiry warning",
              "status": "active",
              "createdAtUtc": "2026-12-02T05:10:00Z",
              "activatedAtUtc": "2026-12-02T05:30:00Z",
              "retiredAtUtc": null
            }
            """,

        ["CreateLetterRule"] = """
            {
              "id": 4,
              "name": "Insurance expiry warning",
              "triggerType": "InsuranceExpiring",
              "thresholdDays": 14,
              "severity": "Warning",
              "coolDownDays": 30,
              "condition": {},
              "templateId": 8,
              "templateName": "Insurance expiry warning",
              "status": "draft",
              "createdAtUtc": "2026-12-12T07:25:00Z",
              "activatedAtUtc": null,
              "retiredAtUtc": null
            }
            """,

        ["ActivateLetterRule"] = """
            {
              "id": 4,
              "name": "Insurance expiry warning",
              "triggerType": "InsuranceExpiring",
              "thresholdDays": 14,
              "severity": "Warning",
              "coolDownDays": 30,
              "condition": {},
              "templateId": 8,
              "templateName": "Insurance expiry warning",
              "status": "active",
              "createdAtUtc": "2026-12-12T07:25:00Z",
              "activatedAtUtc": "2026-12-12T07:26:00Z",
              "retiredAtUtc": null
            }
            """,

        ["RunLetterRule"] = """
            {
              "ruleId": 3,
              "mode": "live",
              "matchedDrivers": 2,
              "sent": 1,
              "suppressed": 1,
              "failed": 0,
              "letters": [
                {
                  "id": 501,
                  "driverId": 41,
                  "driverName": "Rahim Uddin",
                  "templateId": 7,
                  "language": "bn",
                  "status": "sent",
                  "suppressionReason": null,
                  "sentAtUtc": "2026-12-12T08:00:00Z"
                },
                {
                  "id": 502,
                  "driverId": 42,
                  "driverName": "Karim Mia",
                  "templateId": 7,
                  "language": "en",
                  "status": "suppressed",
                  "suppressionReason": "Sent 12 days ago; the cool-down is 30 days.",
                  "sentAtUtc": null
                }
              ]
            }
            """,

        ["ListLetters"] = """
            {
              "items": [
                {
                  "id": 501,
                  "driverId": 41,
                  "ruleId": 3,
                  "templateId": 7,
                  "language": "bn",
                  "status": "sent",
                  "suppressionReason": null,
                  "sentAtUtc": "2026-12-12T08:00:00Z",
                  "createdAtUtc": "2026-12-12T07:59:58Z"
                },
                {
                  "id": 502,
                  "driverId": 42,
                  "ruleId": 3,
                  "templateId": 7,
                  "language": "en",
                  "status": "suppressed",
                  "suppressionReason": "Sent 12 days ago; the cool-down is 30 days.",
                  "sentAtUtc": null,
                  "createdAtUtc": "2026-12-12T07:59:58Z"
                }
              ],
              "page": 1,
              "pageSize": 20,
              "totalCount": 2,
              "totalPages": 1
            }
            """
    };
}
