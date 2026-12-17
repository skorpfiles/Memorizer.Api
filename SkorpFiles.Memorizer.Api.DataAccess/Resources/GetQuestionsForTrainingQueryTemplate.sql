WITH First100Trainings AS (
    SELECT
        t.TrainingResultQuestionId,
        t.TrainingResultTimeSeconds,
        ROW_NUMBER() OVER (PARTITION BY t.TrainingResultQuestionId ORDER BY t.TrainingResultRecordingTime DESC) AS rn
    FROM memorizer.jTrainingResult t
    WHERE t.TrainingResultUserId = @ownerId
),
FilteredTrainings AS (
    SELECT *
    FROM First100Trainings
    WHERE rn <= 100
),
TrainingStatsWithWindow AS (
    SELECT
        ft.TrainingResultQuestionId,
        COUNT(*) OVER (PARTITION BY ft.TrainingResultQuestionId) AS TrainingCount,
        PERCENTILE_CONT(0.5) WITHIN GROUP (ORDER BY ft.TrainingResultTimeSeconds)
            OVER (PARTITION BY ft.TrainingResultQuestionId) AS MedianTrainingTime
    FROM FilteredTrainings ft
),
TrainingStats AS (
    SELECT DISTINCT
        TrainingResultQuestionId,
        TrainingCount,
        MedianTrainingTime
    FROM TrainingStatsWithWindow
),
LatestTrainingTime AS (
    SELECT
        t.TrainingResultQuestionId,
        MAX(t.TrainingResultRecordingTime) AS LastTrainingTime
    FROM memorizer.jTrainingResult t
    WHERE t.TrainingResultUserId = @ownerId
    GROUP BY t.TrainingResultQuestionId
)
SELECT
    q.QuestionId AS Id,
    0 AS Code,
    q.QuestionType,
    q.QuestionText,
    q.QuestionTextIsMarkdown,
    q.QuestionUntypedAnswer,
    q.QuestionUntypedAnswerIsMarkdown,
    q.QuestionIsEnabled,
    q.QuestionReference,
    q.QuestionEstimatedTrainingTimeSeconds,
    q.ObjectCreationTime AS CreationTimeUtc,
    q.ObjectIsRemoved AS IsRemoved,
    q.ObjectRemovalTime AS RemovalTimeUtc,
    (
        SELECT TypedAnswerId, TypedAnswerText, ObjectCreationTime
        FROM memorizer.rTypedAnswer ta
        WHERE ta.QuestionId = q.QuestionId AND ta.ObjectIsRemoved = 0
        FOR JSON PATH
    ) AS TypedAnswersJson,
    qr.QuestionnaireId,
    qr.QuestionnaireName,
    qu.QuestionUserIsNew,
    qu.QuestionUserRating,
    qu.QuestionUserPenaltyPoints,
    qu.QuestionUserLearned,
    CASE 
        WHEN ts.TrainingCount IS NULL THEN q.QuestionEstimatedTrainingTimeSeconds
        WHEN ts.TrainingCount BETWEEN 1 AND 10 THEN 
            CAST(((q.QuestionEstimatedTrainingTimeSeconds * (10 - ts.TrainingCount) + ts.MedianTrainingTime) / (10 - ts.TrainingCount + 1)) AS int)
        ELSE CAST(ts.MedianTrainingTime AS int)
    END AS QuestionActualTrainingTimeSeconds,
    ltt.LastTrainingTime AS LastTrainingTimeUtc
FROM memorizer.rQuestion q
LEFT JOIN TrainingStats ts ON ts.TrainingResultQuestionId = q.QuestionId
LEFT JOIN LatestTrainingTime ltt ON ltt.TrainingResultQuestionId = q.QuestionId
LEFT JOIN memorizer.rQuestionnaire qr ON qr.QuestionnaireId = q.QuestionnaireId
LEFT JOIN memorizer.nnQuestionUser qu ON qu.QuestionId = q.QuestionId AND qu.UserId = @ownerId
-- How many of the labels of the training (the IN list below holds their normalized names) the question carries.
CROSS APPLY (
    SELECT COUNT(DISTINCT ql.NormalizedLabelId) AS CarriedLabelsCount
    FROM memorizer.nnQuestionLabel ql
    INNER JOIN memorizer.rNormalizedLabel nl ON nl.NormalizedLabelId = ql.NormalizedLabelId
    WHERE ql.QuestionId = q.QuestionId
        AND nl.NormalizedLabelName IN ({labelsInClause})
) lc
WHERE q.ObjectIsRemoved = 0
    AND q.QuestionnaireId IN ({questionnairesInClause})
    -- Filtering by the labels of the training (@labelsCount is their number). Without labels (@labelsCount = 0)
    -- every question passes. Otherwise a question matches the labels when it carries all of them
    -- (@shouldBeAllLabelsInQuestion = 1) or at least one of them (@shouldBeAllLabelsInQuestion = 0),
    -- and it passes when it matches (@labelsShouldBeAbsent = 0) or when it doesn't (@labelsShouldBeAbsent = 1).
    AND (
        @labelsCount = 0
        OR (@labelsShouldBeAbsent = 0
            AND lc.CarriedLabelsCount >= CASE WHEN @shouldBeAllLabelsInQuestion = 1 THEN @labelsCount ELSE 1 END)
        OR (@labelsShouldBeAbsent = 1
            AND lc.CarriedLabelsCount < CASE WHEN @shouldBeAllLabelsInQuestion = 1 THEN @labelsCount ELSE 1 END)
    );