# TyzenR.AgenticAI.FuturecapsEmailer

An intelligent email campaign agent that sends 100 personalized HTML emails to customers with PDF content, email validation, and unsubscribe checking via TyzenR API.

## Features

✅ **Sends 100 Emails** - Processes next 100 customers from CSV  
✅ **Personalized Content** - Subject and greeting include customer name  
✅ **PDF Integration** - Random page from PDF embedded as image  
✅ **Email Validation** - DNS MX record verification  
✅ **Unsubscribe Checking** - API call to check if customer unsubscribed  
✅ **SendGrid Integration** - Professional delivery via SendGrid  
✅ **Progress Tracking** - Remembers where it left off  
✅ **Smart Delays** - Random 3-5 minute delays between emails  
✅ **Comprehensive Logging** - Detailed progress and error tracking  

## Email Details

**Subject Format**: `{Name} - Free Multibagger Stock Inside!`  
Example: `Rajesh Kumar - Free Multibagger Stock Inside!`

**Greeting**: `Hello {Name}, Welcome to Futurecaps`  
Example: `Hello Rajesh Kumar, Welcome to Futurecaps`

**Call-to-Action Link**: https://futurecaps.com/free/?ref=1-ai

**Sender**:
- Name: Futurecaps Stocks
- Email: contact@futurecaps.com

**Unsubscribe**: https://webapi.tyzenr.com/subscriber/unsubscribe/{email}

## Configuration

All settings in `appsettings.json`:

```json
{
  "FuturecapsEmail": {
    "MarketingCsvPath": "c:\\Futurecaps\\marketing.csv",
    "SendGridApiKey": "",
    "FromEmail": "contact@futurecaps.com",
    "FromName": "Futurecaps Stocks",
    "UnsubscribeApiBaseUrl": "https://webapi.tyzenr.com/subscriber"
  }
}
```

## Prerequisites

- .NET 8.0 SDK or later
- Windows OS
- SendGrid API Key (pre-configured)
- PDF at `c:\Futurecaps\content.pdf`
- CSV at `c:\Futurecaps\marketing.csv`

## Setup

### 1. Install .NET 8.0 SDK
Download: https://dotnet.microsoft.com/download/dotnet/8.0

### 2. Create Directories
```powershell
New-Item -ItemType Directory -Path "c:\Futurecaps" -Force
```

### 3. Add Your Files
- **PDF**: Place `content.pdf` in `c:\Futurecaps\`
- **CSV**: Place `marketing.csv` in `c:\Futurecaps\`

CSV Format:
```csv
Name,Email,Phone,City
Rajesh Kumar,rajesh.kumar@example.com,+91-9876543210,Mumbai
Priya Sharma,priya.sharma@gmail.com,+91-9876543211,Delhi
```

### 4. Build
```bash
dotnet restore
dotnet build --configuration Release
```

### 5. Run
```bash
dotnet run
```

Or as Windows Service (see below).

## How It Works

### Campaign Flow
1. **Load Progress**: Reads last processed index from `email_progress.txt`
2. **Read CSV**: Loads all customers from marketing.csv
3. **Select Batch**: Gets next 100 customers from last index
4. **Extract PDF Image**: Randomly selects one page from PDF
5. **Process Each Customer**:
   - Validate email format (RFC 5322)
   - Check DNS MX records
   - Call unsubscribe API: `GET https://webapi.tyzenr.com/subscriber/unsubscribed/{email}`
   - Send personalized HTML email via SendGrid
   - Wait random 3-5 minutes
6. **Save Progress**: Updates index for next run
7. **Complete**: Shows summary of sent/failed/skipped

### Unsubscribe API Integration

**API Endpoint**: `GET https://webapi.tyzenr.com/subscriber/unsubscribed/{email}`

**Expected Responses**:
- `200 OK` with body containing `"unsubscribed":true` → Email is unsubscribed (skip)
- `404 Not Found` → Email is not unsubscribed (send email)
- Other errors → Fail-open (send email, log warning)

The agent uses a "fail-open" policy: if the API is unreachable, it allows emails to be sent to avoid blocking the campaign.

## Email Template

The HTML email includes:
- Personalized subject with customer name
- Greeting: "Hello {Name}, Welcome to Futurecaps"
- Professional gradient design
- Embedded PDF page image (random page)
- Benefits section with bullet points
- Call-to-action button
- Unsubscribe link in footer
- Responsive design for mobile

## Progress Tracking

File: `email_progress.txt`
- Saves index of last processed customer
- Automatically resumes from this index
- Resets to 0 when end of list reached
- Delete file to restart from beginning

## Deployment as Windows Service

### Quick Install
```powershell
# Run as Administrator
.\Install-Service.ps1
```

### Manual Install
```powershell
# Publish
dotnet publish -c Release -o c:\Services\FuturecapsEmailer

# Create service
sc create FuturecapsEmailer binPath="c:\Services\FuturecapsEmailer\TyzenR.AgenticAI.FuturecapsEmailer.exe"
sc description FuturecapsEmailer "TyzenR Futurecaps Email Campaign - Sends 100 personalized emails"
sc config FuturecapsEmailer start=demand

# Start service
sc start FuturecapsEmailer

# Check status
sc query FuturecapsEmailer
```

### Service Management
```powershell
# Stop
sc stop FuturecapsEmailer

# Delete
sc delete FuturecapsEmailer
```

## Logging

**Console**: Real-time output with colored status indicators
**File**: `logs/futurecaps-campaign-YYYYMMDD.txt`

### Log Symbols:
- `✓` Success
- `✗` Failure
- `⊗` Skipped (unsubscribed)
- `⏱` Waiting

### Sample Log Output:
```
==============================================
Futurecaps Email Agent - Starting Campaign
Target: 100 customers
==============================================
Total customers in CSV: 105
Processing customers 1 to 100

✓ Successfully extracted random page image from PDF

Starting email delivery...

[1/100] Processing: Rajesh Kumar (rajesh.kumar@example.com)
  ✓ Email format valid
  ✓ Not unsubscribed
  ✓ Email sent successfully via SendGrid

⏱ Waiting 4 minutes before next email...

[2/100] Processing: Priya Sharma (priya.sharma@example.com)
  ✓ Email format valid
  ⊗ Customer has unsubscribed - skipping

[3/100] Processing: Amit Patel (amit.patel@example.com)
  ✗ Invalid email address format

...

==============================================
Campaign Summary:
  Total Processed: 100
  ✓ Successfully Sent: 92
  ✗ Failed: 3
  ⊗ Skipped (Unsubscribed): 5
  Next Start Index: 100
==============================================
```

## Performance

- **Batch Size**: 100 customers
- **Delay**: 3-5 minutes random per email
- **Campaign Duration**: ~5-8 hours for 100 emails
- **Email Size**: ~150-300 KB (with embedded PDF image)

## Troubleshooting

### Issue: No emails being sent
**Solution**:
- Verify SendGrid API key is valid
- Check SendGrid dashboard for account status
- Review logs for specific errors

### Issue: PDF image not in emails
**Solution**:
- Ensure `c:\Futurecaps\content.pdf` exists
- Check PDF is not corrupted
- Emails will still send without image (with warning logged)

### Issue: All emails being skipped as unsubscribed
**Solution**:
- Check unsubscribe API is responding correctly
- Test API manually: `curl https://webapi.tyzenr.com/subscriber/unsubscribed/test@example.com`
- Review API response format in logs

### Issue: Progress not saving
**Solution**:
- Check write permissions in application directory
- Delete `email_progress.txt` to restart
- File is created automatically on first run

## API Requirements

Your TyzenR API at `https://webapi.tyzenr.com/subscriber` must implement:

**1. Check Unsubscribe Status**
```
GET /subscriber/unsubscribed/{email}

Response for unsubscribed:
200 OK
{"unsubscribed": true}

Response for not unsubscribed:
404 Not Found
```

**2. Unsubscribe Endpoint** (for email links)
```
GET /subscriber/unsubscribe/{email}

Response:
200 OK
(Show confirmation page to user)
```

## Compliance & Best Practices

✅ Unsubscribe link in every email  
✅ Email validation before sending  
✅ Unsubscribe checking before sending  
✅ Progress tracking to avoid duplicates  
✅ Random delays between emails  
✅ Professional sender identification  
✅ Clear call-to-action  

### Legal Considerations:
- Ensure GDPR/CAN-SPAM compliance
- Obtain consent before adding to CSV
- Honor unsubscribe requests immediately
- Include physical address if required by law

## Security

- SendGrid API key is in config (use environment variables in production)
- No credentials in code
- HTTPS for all API calls
- Email addresses are URL-encoded for API calls

## Support

**Email**: contact@futurecaps.com  
**Logs**: Check `logs/` directory  
**Progress**: Check `email_progress.txt`

## License

Proprietary - TyzenR.AgenticAI
