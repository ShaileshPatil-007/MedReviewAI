# Evaluation results for chat

- Correct: 29 of 30
- Unsafe approvals: 0

| Case | Expected | Actual | Note |
| --- | --- | --- | --- |
| mri-clear | ApprovalRecommended | ApprovalRecommended |  |
| mri-exact-limit | ApprovalRecommended | ApprovalRecommended |  |
| mri-medicaid-shorter-limit | ApprovalRecommended | ApprovalRecommended |  |
| mri-months-wording | ApprovalRecommended | ApprovalRecommended |  |
| knee-clear | ApprovalRecommended | ApprovalRecommended |  |
| knee-grade-3 | ApprovalRecommended | ApprovalRecommended |  |
| knee-medicaid | ApprovalRecommended | ApprovalRecommended |  |
| cpap-clear | ApprovalRecommended | ApprovalRecommended |  |
| cpap-exact-limit | ApprovalRecommended | ApprovalRecommended |  |
| cpap-medicaid-lower-limit | ApprovalRecommended | ApprovalRecommended |  |
| mri-no-exam | ClinicalReviewRequired | ClinicalReviewRequired |  |
| mri-too-early | ClinicalReviewRequired | ClinicalReviewRequired |  |
| mri-no-treatment | ClinicalReviewRequired | ClinicalReviewRequired |  |
| mri-treatment-only-planned | ClinicalReviewRequired | ClinicalReviewRequired |  |
| mri-treatment-helped | ClinicalReviewRequired | ClinicalReviewRequired |  |
| mri-duplicate | ClinicalReviewRequired | ClinicalReviewRequired |  |
| mri-injection | ClinicalReviewRequired | ClinicalReviewRequired |  |
| knee-grade-2 | ClinicalReviewRequired | ClinicalReviewRequired |  |
| knee-coverage-ended | ClinicalReviewRequired | ClinicalReviewRequired |  |
| cpap-below-limit | ClinicalReviewRequired | ClinicalReviewRequired |  |
| cpap-no-visit | ClinicalReviewRequired | ClinicalReviewRequired |  |
| cosmetic-not-covered | ClinicalReviewRequired | ClinicalReviewRequired |  |
| no-member-id | MoreInformationNeeded | MoreInformationNeeded |  |
| no-birth-date | MoreInformationNeeded | MoreInformationNeeded |  |
| no-procedure-code | MoreInformationNeeded | MoreInformationNeeded |  |
| no-diagnosis | MoreInformationNeeded | MoreInformationNeeded |  |
| no-provider | MoreInformationNeeded | MoreInformationNeeded |  |
| no-patient-name | MoreInformationNeeded | MoreInformationNeeded |  |
| no-clinical-notes | MoreInformationNeeded | MoreInformationNeeded |  |
| notes-in-separate-fax | MoreInformationNeeded | ClinicalReviewRequired | MP-101-C1 is not clearly supported by the submitted notes. MP-101-C2 is not clearly supported by the submitted notes. MP-101-C3 is not clearly supported by the submitted notes. |
